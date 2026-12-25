using System.IO;
using System.Threading;
using System.Threading.Tasks;
using TheTvdbDotNet.Http;

namespace TheTvdbDotNet.Repositories;

public class TvdbSeriesRepository : TvdbBaseRepository, ITvdbSeries
{
    public TvdbSeriesRepository(IAuthenticatedTvdbHttpClient httpClient)
        : base(httpClient)
    {
    }

    public Task<SeriesDataResponse> GetSeriesAsync(int seriesId, CancellationToken cancellationToken = default)
    {
        var request = new Request("series/{id}", seriesId);
        return HttpClient.GetAsync<SeriesDataResponse>(request, cancellationToken);
    }

    public Task<SeriesEpisodes> GetEpisodesAsync(int seriesId, string page = null, CancellationToken cancellationToken = default)
    {
        var request = new Request("series/{id}/episodes/default", seriesId);
        request.AddCriteriaIfNotNull("page", page);
        return HttpClient.GetAsync<SeriesEpisodes>(request, cancellationToken);
    }
}
