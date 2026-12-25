using AwesomeAssertions;
using NSubstitute;
using TheTvdbDotNet;

namespace TheTvDbDotNet.Tests;

/// <summary>
///     Tests that all the pages of a show's episodes are fetched.
/// </summary>
public class GetAllEpisodesTests
{
    private const int SeriesId = 42;

    private readonly ITvdbSeries series = Substitute.For<ITvdbSeries>();

    [Fact]
    public async Task A_Single_Page_Is_Requested_Once()
    {
        SetPage(0, hasNext: false, 1, 2);

        var episodes = await series.GetAllEpisodesAsync(SeriesId, cancellationToken: TestContext.Current.CancellationToken);

        episodes.Select(x => x.Id).Should().Equal(1, 2);
        await series.Received(1).GetEpisodesAsync(SeriesId, Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Pages_Are_Followed_Until_There_Is_No_Next_One()
    {
        SetPage(0, hasNext: true, 1, 2);
        SetPage(1, hasNext: true, 3);
        SetPage(2, hasNext: false, 4, 5);

        var episodes = await series.GetAllEpisodesAsync(SeriesId, cancellationToken: TestContext.Current.CancellationToken);

        episodes.Select(x => x.Id).Should().Equal(1, 2, 3, 4, 5);
        await series.Received(3).GetEpisodesAsync(SeriesId, Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_Page_Without_Episodes_Adds_Nothing()
    {
        SetPage(0, hasNext: true, 1);
        series.GetEpisodesAsync(SeriesId, "1", Arg.Any<CancellationToken>())
            .Returns(new SeriesEpisodes { Data = new SeriesEpisodesData { Episodes = null! }, Links = new Links() });

        var episodes = await series.GetAllEpisodesAsync(SeriesId, cancellationToken: TestContext.Current.CancellationToken);

        episodes.Select(x => x.Id).Should().Equal(1);
    }

    [Fact]
    public async Task A_First_Page_Without_Episodes_Gives_None()
    {
        series.GetEpisodesAsync(SeriesId, "0", Arg.Any<CancellationToken>())
            .Returns(new SeriesEpisodes { Data = new SeriesEpisodesData { Episodes = null! } });

        var episodes = await series.GetAllEpisodesAsync(SeriesId, cancellationToken: TestContext.Current.CancellationToken);

        episodes.Should().BeEmpty();
    }

    [Fact]
    public async Task A_Response_Without_Links_Is_The_Last_Page()
    {
        series.GetEpisodesAsync(SeriesId, "0", Arg.Any<CancellationToken>())
            .Returns(new SeriesEpisodes { Data = new SeriesEpisodesData { Episodes = [new BasicEpisode { Id = 7 }] } });

        var episodes = await series.GetAllEpisodesAsync(SeriesId, cancellationToken: TestContext.Current.CancellationToken);

        episodes.Select(x => x.Id).Should().Equal(7);
    }

    [Fact]
    public async Task The_Cancellation_Token_Is_Passed_For_Every_Page()
    {
        using var cancellation = new CancellationTokenSource();
        SetPage(0, hasNext: true, 1);
        SetPage(1, hasNext: false, 2);

        await series.GetAllEpisodesAsync(SeriesId, cancellation.Token);

        await series.Received(2).GetEpisodesAsync(SeriesId, Arg.Any<string>(), cancellation.Token);
    }

    private void SetPage(int page, bool hasNext, params int[] episodeIds)
        => series.GetEpisodesAsync(SeriesId, page.ToString(), Arg.Any<CancellationToken>())
            .Returns(
                new SeriesEpisodes
                {
                    Data = new SeriesEpisodesData
                    {
                        Episodes = [.. episodeIds.Select(id => new BasicEpisode { Id = id })],
                    },
                    Links = new Links { Next = hasNext ? "next" : null! },
                });
}
