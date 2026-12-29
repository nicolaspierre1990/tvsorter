using System;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using TheTvdbDotNet;
using TVSorter.Model;

namespace TVSorter.Ui.Services;

/// <summary>
///     Gets the posters of the shows. Each is downloaded once and kept in the images folder.
/// </summary>
public class PosterService(ITvdbSeries series, ILogger<PosterService> logger)
{
    // TheTVDB gives most images as a full address, and some as a path on this server.
    private static readonly Uri ArtworkServer = new("https://artworks.thetvdb.com/");

    private readonly HttpClient _httpClient = new() { Timeout = TimeSpan.FromSeconds(30) };

    /// <summary>
    ///     Gets the path of the poster of a show, downloading it if it isn't there yet.
    /// </summary>
    /// <returns>The path of the image, or null if the show has none or it can't be downloaded.</returns>
    public async Task<string?> GetPosterAsync(TvShow show, CancellationToken cancellationToken = default)
    {
        var path = Path.Combine(AppPaths.ImagesDirectory, $"{show.TvdbId}.jpg");
        if (File.Exists(path))
        {
            return path;
        }

        try
        {
            var image = (await series.GetSeriesAsync(show.TvdbId, cancellationToken))?.Data?.Image;
            if (string.IsNullOrWhiteSpace(image))
            {
                return null;
            }

            var content = await _httpClient.GetByteArrayAsync(new Uri(ArtworkServer, image), cancellationToken);

            // Written under another name first, so an interrupted write leaves no broken poster behind.
            Directory.CreateDirectory(AppPaths.ImagesDirectory);
            var temporary = $"{path}.{Guid.NewGuid():N}.tmp";
            await File.WriteAllBytesAsync(temporary, content, CancellationToken.None);
            File.Move(temporary, path, overwrite: true);
            return path;
        }
        catch (Exception) when (cancellationToken.IsCancellationRequested)
        {
            // Another show was selected in the meantime.
            return null;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to download the poster of {ShowName}", show.Name);
            return null;
        }
    }
}
