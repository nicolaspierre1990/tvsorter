using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace TheTvdbDotNet;

public interface ITvdbSeries
{
    Task<SeriesEpisodes> GetEpisodesAsync(int seriesId, string page = null, CancellationToken cancellationToken = default);

    Task<SeriesDataResponse> GetSeriesAsync(int seriesId, CancellationToken cancellationToken = default);
}
