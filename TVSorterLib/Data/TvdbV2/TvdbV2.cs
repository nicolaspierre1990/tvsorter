using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TheTvdbDotNet;
using TVSorter.Model;

namespace TVSorter.Data.TvdbV2;

public class TvdbV2(ITvdbSeries series, ITvdbSearch search, ITvdbUpdate update, IStreamWriter streamWriter, ILogger<TvdbV2> logger) : IDataProvider
{
    private readonly ILogger<TvdbV2> logger = logger;
    private static string TvDbArtWorkBaseUri = "https://artworks.thetvdb.com{0}";
    private readonly ITvdbSearch search = search;
    private readonly ITvdbSeries series = series;
    private readonly IStreamWriter streamWriter = streamWriter;
    private readonly ITvdbUpdate update = update;

    /// <inheritdoc/>
    public List<TvShow> SearchShow(string name)
    {
        throw new NotSupportedException("Synchronous search is not supported. Use SearchShowAsync instead.");
        //try
        //{
        //    return SearchShowAsync(name).GetAwaiter().GetResult();
        //}
        //catch (TvdbRequestException)
        //{
        //    return [];
        //}
    }

    public async Task<List<TvShow>> SearchShowAsync(string name, CancellationToken cancellationToken = default)
    {
        try
        {
            var series = await search.SeriesSearchAsync(name).ConfigureAwait(false);
            return [.. series.Data
                .Select(x => new TvShow { Name = x.SeriesName, TvdbId = x.Id, FolderName = x.SeriesName, Banner = x.Banner, Overview = x.Overview })];
        }
        catch (TvdbRequestException)
        {
            return [];
        }
    }

    public void UpdateShow(TvShow show) => UpdateShowAsync(show).GetAwaiter().GetResult();

    public async Task UpdateShowAsync(TvShow show, CancellationToken cancellationToken = default)
    {
        var newSeries = await series.GetSeriesAsync(show.TvdbId);
        var newEpisodesResult = await series.GetAllEpisodesAsync(show.TvdbId, cancellationToken: cancellationToken);
        var newEpisodes = newEpisodesResult.Select(
                x => new Episode
                {
                    TvdbId = x.Id.ToString(),
                    ShowId = show.TvdbId,
                    EpisodeNumber = x.EpisodeNumber,
                    SeasonNumber = x.SeasonNumber,
                    FirstAir = x.Aired.ValidateTime() ? DateTime.Parse(x.Aired) : DateTime.Parse("1970-01-01"),
                    Name = x.Name ?? string.Empty,
                    Show = show
                })
            .ToList();

        if (show.Episodes != null)
        {
            foreach (var episode in newEpisodes)
            {
                var currentEpisode = show.Episodes.FirstOrDefault(x => x.Equals(episode));
                if (currentEpisode != null)
                {
                    episode.OriginalFileName = currentEpisode.OriginalFileName;
                    episode.FileCount = currentEpisode.FileCount;
                }
            }
        }

        show.Year = newSeries.Data.Year;
        show.Overview = newSeries.Data.Overview;
        show.Episodes = newEpisodes;
        show.LastUpdated = DateTime.UtcNow;
    }

    public IEnumerable<TvShow> UpdateShows(IList<TvShow> shows) => UpdateShowsAsync(shows).GetAwaiter().GetResult();

    public async Task<IEnumerable<TvShow>> UpdateShowsAsync(IList<TvShow> shows, CancellationToken cancellationToken = default)
    {
        var firstUpdate = shows.Min(x => x.LastUpdated);
        List<int> updateIds;

        // Only get the updates if the date is less than a month ago.
        if (firstUpdate > DateTime.Today.Subtract(TimeSpan.FromDays(30)))
        {
            updateIds = update.GetUpdatesAsync(firstUpdate).Result.Data.Select(x => x.Id).ToList();
        }
        else
        {
            updateIds = shows.Select(x => x.TvdbId).ToList();
        }

        var updated = 0;
        foreach (var show in shows)
        {
            TaskProgress.Report(this, updated++, shows.Count, show.Name);

            // Skip the show if it isn't in the updateIds list.
            if (!updateIds.Contains(show.TvdbId))
            {
                logger.LogInformation("No updates for {ShowName}", show.Name);

                // Update the last updated time anyway, it is still up to date at this time.
                show.LastUpdated = DateTime.UtcNow;
            }
            else
            {
                await UpdateShowAsync(show, cancellationToken);
            }
        }

        TaskProgress.Report(this, shows.Count, shows.Count);

        return shows;
    }
}
