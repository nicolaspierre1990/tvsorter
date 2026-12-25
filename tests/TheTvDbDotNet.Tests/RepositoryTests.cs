using AwesomeAssertions;
using NSubstitute;
using TheTvdbDotNet;
using TheTvdbDotNet.Http;
using TheTvdbDotNet.Repositories;

namespace TheTvDbDotNet.Tests;

/// <summary>
///     Tests that the repositories ask the API for the right resource.
/// </summary>
public class RepositoryTests
{
    private readonly IAuthenticatedTvdbHttpClient httpClient = Substitute.For<IAuthenticatedTvdbHttpClient>();

    [Fact]
    public async Task GetSeries_Requests_The_Series()
    {
        var expected = new SeriesDataResponse();
        httpClient.GetAsync<SeriesDataResponse>(Arg.Any<Request>(), Arg.Any<CancellationToken>()).Returns(expected);

        var result = await new TvdbSeriesRepository(httpClient).GetSeriesAsync(42, cancellationToken: TestContext.Current.CancellationToken);

        result.Should().BeSameAs(expected);
        await httpClient.Received(1).GetAsync<SeriesDataResponse>(IsRequest("series/42"), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetEpisodes_Requests_The_Page()
    {
        await new TvdbSeriesRepository(httpClient).GetEpisodesAsync(42, "3", cancellationToken: TestContext.Current.CancellationToken);

        await httpClient.Received(1)
            .GetAsync<SeriesEpisodes>(IsRequest("series/42/episodes/default?page=3"), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetEpisodes_Without_A_Page_Requests_No_Page()
    {
        await new TvdbSeriesRepository(httpClient).GetEpisodesAsync(42, cancellationToken: TestContext.Current.CancellationToken);

        await httpClient.Received(1)
            .GetAsync<SeriesEpisodes>(IsRequest("series/42/episodes/default"), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetEpisodes_Passes_The_Cancellation_Token()
    {
        using var cancellation = new CancellationTokenSource();

        await new TvdbSeriesRepository(httpClient).GetEpisodesAsync(42, "0", cancellation.Token);

        await httpClient.Received(1).GetAsync<SeriesEpisodes>(Arg.Any<Request>(), cancellation.Token);
    }

    [Fact]
    public async Task SeriesSearch_Searches_Series_By_Name()
    {
        await new TvdbSearchRepository(httpClient).SeriesSearchAsync("The Show");

        await httpClient.Received(1)
            .GetAsync<SeriesSearch>(IsRequest("search?query=The%20Show&type=series"), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetUpdates_Sends_The_Times_As_Unix_Timestamps()
    {
        var from = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var to = new DateTime(2020, 1, 2, 0, 0, 0, DateTimeKind.Utc);

        await new TvdbUpdateRepository(httpClient).GetUpdatesAsync(from, to);

        await httpClient.Received(1).GetAsync<UpdateData>(
            IsRequest("/updated/query?fromTime=1577836800&toTime=1577923200"),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetUpdates_Without_An_End_Sends_Only_The_Start()
    {
        var from = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        await new TvdbUpdateRepository(httpClient).GetUpdatesAsync(from);

        await httpClient.Received(1)
            .GetAsync<UpdateData>(IsRequest("/updated/query?fromTime=1577836800"), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetUpdates_Converts_A_Local_Time_To_Utc()
    {
        var utc = new DateTime(2020, 6, 1, 12, 0, 0, DateTimeKind.Utc);

        await new TvdbUpdateRepository(httpClient).GetUpdatesAsync(utc.ToLocalTime());

        await httpClient.Received(1)
            .GetAsync<UpdateData>(IsRequest("/updated/query?fromTime=1591012800"), Arg.Any<CancellationToken>());
    }

    private static Request IsRequest(string expected) => Arg.Is<Request>(x => x.BuildRequest() == expected);
}
