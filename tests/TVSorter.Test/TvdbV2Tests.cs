using Microsoft.Extensions.Logging.Abstractions;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AwesomeAssertions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using TheTvdbDotNet;
using TVSorter.Data.TvdbV2;
using TVSorter.Model;
using Xunit;
using Episode = TVSorter.Model.Episode;

namespace TVSorter.Test;

/// <summary>
///     Tests the data provider that reads the shows and episodes from TheTVDB.
/// </summary>
public class TvdbV2Tests
{
    private readonly ITvdbSeries series = Substitute.For<ITvdbSeries>();

    private readonly ITvdbSearch search = Substitute.For<ITvdbSearch>();

    private readonly ITvdbUpdate update = Substitute.For<ITvdbUpdate>();

    private readonly TvdbV2 provider;

    public TvdbV2Tests() => provider = new TvdbV2(series, search, update, NullLogger<TvdbV2>.Instance);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <summary>
    ///     Makes TheTVDB return a series with the given episodes.
    /// </summary>
    private void SetupSeries(int id, params BasicEpisode[] episodes)
    {
        series.GetSeriesAsync(id, Arg.Any<CancellationToken>())
            .Returns(new SeriesDataResponse { Data = new TheTvdbDotNet.Data { Year = "2020", Overview = $"Overview of {id}" } });
        series.GetEpisodesAsync(id, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new SeriesEpisodes { Data = new SeriesEpisodesData { Episodes = episodes } });
    }

    [Fact]
    public async Task SearchMapsTheResults()
    {
        search.SeriesSearchAsync("alpha").Returns(
            new SeriesSearch
            {
                Data =
                [
                    new SeriesSearchData { Id = 1, SeriesName = "Alpha", Banner = "alpha.jpg", Overview = "About Alpha" },
                    new SeriesSearchData { Id = 2, SeriesName = "Alpha Two" },
                ],
            });

        var shows = await provider.SearchShowAsync("alpha", Token);

        shows.Select(x => x.TvdbId).Should().Equal(1, 2);
        shows[0].Name.Should().Be("Alpha");
        shows[0].FolderName.Should().Be("Alpha");
        shows[0].Banner.Should().Be("alpha.jpg");
        shows[0].Overview.Should().Be("About Alpha");
    }

    [Fact]
    public async Task SearchWithoutResultsIsEmpty()
    {
        // TheTVDB answers a search without results with an error.
        search.SeriesSearchAsync("nothing").ThrowsAsync(new TvdbRequestException("Not found"));

        (await provider.SearchShowAsync("nothing", Token)).Should().BeEmpty();
    }

    [Fact]
    public async Task UpdateReplacesTheEpisodesAndKeepsWhatIsKnownAboutTheFiles()
    {
        SetupSeries(
            1,
            new BasicEpisode { Id = 11, SeasonNumber = 1, EpisodeNumber = 1, Name = "One", Aired = "2020-01-02" },
            new BasicEpisode { Id = 12, SeasonNumber = 1, EpisodeNumber = 2, Name = null, Aired = "not a date" });
        var show = new TvShow
        {
            TvdbId = 1,
            Name = "Alpha",
            Episodes =
            [
                new Episode { TvdbId = "11", Name = "Old name", FileCount = 2, OriginalFileName = "alpha.s01e01.avi" },
                new Episode { TvdbId = "99", Name = "No longer there" },
            ],
        };

        await provider.UpdateShowAsync(show, Token);

        show.Year.Should().Be("2020");
        show.Overview.Should().Be("Overview of 1");
        show.LastUpdated.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromMinutes(1));
        show.Episodes.Select(x => x.TvdbId).Should().Equal("11", "12");

        var one = show.Episodes[0];
        one.Name.Should().Be("One");
        one.FirstAir.Should().Be(new DateTime(2020, 1, 2));
        one.ShowId.Should().Be(1);
        one.Show.Should().BeSameAs(show);
        one.FileCount.Should().Be(2);
        one.OriginalFileName.Should().Be("alpha.s01e01.avi");

        // Without a name or a date that can be read.
        var two = show.Episodes[1];
        two.Name.Should().BeEmpty();
        two.FirstAir.Should().Be(new DateTime(1970, 1, 1));
        two.FileCount.Should().Be(0);
    }

    [Fact]
    public async Task UpdateOfAShowWithoutEpisodesAddsThem()
    {
        SetupSeries(1, new BasicEpisode { Id = 11, SeasonNumber = 1, EpisodeNumber = 1, Name = "One", Aired = "2020-01-02" });
        var show = new TvShow { TvdbId = 1, Name = "Alpha" };

        await provider.UpdateShowAsync(show, Token);

        show.Episodes.Should().ContainSingle().Which.Name.Should().Be("One");
    }

    [Fact]
    public async Task RecentlyUpdatedShowsAreOnlyUpdatedWhenTheTvdbChangedThem()
    {
        SetupSeries(1, new BasicEpisode { Id = 11, Name = "One" });
        SetupSeries(2, new BasicEpisode { Id = 21, Name = "One" });
        var lastUpdated = DateTime.Today.AddDays(-2);
        var changed = new TvShow { TvdbId = 1, Name = "Changed", LastUpdated = lastUpdated };
        var unchanged = new TvShow { TvdbId = 2, Name = "Unchanged", LastUpdated = lastUpdated };
        update.GetUpdatesAsync(lastUpdated, Arg.Any<DateTime?>())
            .Returns(new UpdateData { Data = [new Update { Id = 1 }, new Update { Id = 500 }] });

        var progress = new List<TaskProgressEventArgs>();
        void OnProgress(object sender, TaskProgressEventArgs e)
        {
            if (ReferenceEquals(sender, provider))
            {
                progress.Add(e);
            }
        }

        TaskProgress.ProgressChanged += OnProgress;
        IEnumerable<TvShow> result;
        try
        {
            result = await provider.UpdateShowsAsync([changed, unchanged], Token);
        }
        finally
        {
            TaskProgress.ProgressChanged -= OnProgress;
        }

        result.Should().Equal(changed, unchanged);
        changed.Episodes.Should().ContainSingle();
        unchanged.Episodes.Should().BeNull("it was not read from TheTVDB");
        unchanged.LastUpdated.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromMinutes(1), "it is up to date as of now");
        await series.DidNotReceive().GetSeriesAsync(2, Arg.Any<CancellationToken>());

        // A step per show, and one when it is done.
        progress.Select(x => x.Current).Should().Equal(0, 1, 2);
        progress.Should().OnlyContain(x => x.Total == 2);
    }

    [Fact]
    public async Task ShowsNotUpdatedForALongTimeAreAllUpdated()
    {
        SetupSeries(1, new BasicEpisode { Id = 11, Name = "One" });
        SetupSeries(2, new BasicEpisode { Id = 21, Name = "One" });
        var recent = new TvShow { TvdbId = 1, Name = "Recent", LastUpdated = DateTime.Today };
        var old = new TvShow { TvdbId = 2, Name = "Old", LastUpdated = DateTime.Today.AddDays(-60) };

        await provider.UpdateShowsAsync([recent, old], Token);

        // TheTVDB only knows the changes of the last month.
        await update.DidNotReceiveWithAnyArgs().GetUpdatesAsync(default, default);
        recent.Episodes.Should().ContainSingle();
        old.Episodes.Should().ContainSingle();
    }
}
