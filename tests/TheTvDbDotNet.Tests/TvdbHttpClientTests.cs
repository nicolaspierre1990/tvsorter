using System.Net;
using System.Text;
using AwesomeAssertions;
using TheTvdbDotNet;
using TheTvdbDotNet.Authentication;
using TheTvdbDotNet.Http;

namespace TheTvDbDotNet.Tests;

/// <summary>
///     Tests the HTTP client against a handler that records the request and returns a canned response.
/// </summary>
public class TvdbHttpClientTests
{
    private readonly RecordingHandler handler = new();
    private readonly TvdbHttpClient client;

    public TvdbHttpClientTests()
    {
        client = new TvdbHttpClient(new HttpClient(handler));
    }

    [Fact]
    public async Task Get_Requests_The_Api_And_Deserializes_The_Response()
    {
        handler.Respond(HttpStatusCode.OK, """{"data":[{"id":5,"lastUpdated":10},{"id":6,"lastUpdated":11}]}""");

        var result = await client.GetResponseAsync<UpdateData>("updated/query?fromTime=1", cancellationToken: TestContext.Current.CancellationToken);

        result.Data.Select(x => x.Id).Should().Equal(5, 6);
        handler.Request!.Method.Should().Be(HttpMethod.Get);
        handler.Request.RequestUri.Should().Be(new Uri("https://api4.thetvdb.com/v4/updated/query?fromTime=1"));
        handler.Request.Headers.Accept.Should().Contain(x => x.MediaType == "application/json");
    }

    [Fact]
    public async Task Post_Sends_The_Data_As_Json()
    {
        handler.Respond(HttpStatusCode.OK, """{"status":"success","data":{"token":"the-token"}}""");

        var result = await client.PostResponseAsync<LoginResponse>("login", new LoginRequest { ApiKey = "key" }, cancellationToken: TestContext.Current.CancellationToken);

        result.Data.Token.Should().Be("the-token");
        handler.Request!.Method.Should().Be(HttpMethod.Post);
        handler.Request.RequestUri.Should().Be(new Uri("https://api4.thetvdb.com/v4/login"));
        handler.RequestBody.Should().Be("""{"apiKey":"key"}""");
        handler.Request.Content!.Headers.ContentType!.MediaType.Should().Be("application/json");
    }

    [Fact]
    public async Task An_Error_Response_Throws_With_The_Error_Of_The_Api()
    {
        handler.Respond(HttpStatusCode.Unauthorized, """{"error":"Not authorized"}""");

        var get = () => client.GetResponseAsync<UpdateData>("updated/query");

        (await get.Should().ThrowAsync<TvdbRequestException>()).WithMessage("Not authorized");
    }

    [Fact]
    public async Task The_Authorization_Header_Is_Sent_Once_Set()
    {
        handler.Respond(HttpStatusCode.OK, "{}");
        client.SetAuthorizationHeader("the-token");

        await client.GetResponseAsync<UpdateData>("updated/query", cancellationToken: TestContext.Current.CancellationToken);

        handler.Request!.Headers.Authorization!.Scheme.Should().Be("Bearer");
        handler.Request.Headers.Authorization.Parameter.Should().Be("the-token");
    }

    [Fact]
    public async Task Episodes_Are_Deserialized_With_Their_Links()
    {
        handler.Respond(
            HttpStatusCode.OK,
            """{"data":{"episodes":[{"id":1,"name":"Pilot","seasonNumber":1,"number":1,"aired":"2020-01-01"}]},"links":{"self":"a","next":"b"}}""");

        var result = await client.GetResponseAsync<SeriesEpisodes>("series/1/episodes/default", cancellationToken: TestContext.Current.CancellationToken);

        result.Data.Episodes.Should().ContainSingle().Which.Id.Should().Be(1);
        result.Links.Next.Should().Be("b");
    }

    [Fact]
    public async Task A_Stream_Is_The_Body_Of_The_Response()
    {
        handler.Respond(HttpStatusCode.OK, "the content");

        await using var stream = await client.GetStreamAsync("banners/1.jpg", TestContext.Current.CancellationToken);

        using var reader = new StreamReader(stream);
        (await reader.ReadToEndAsync(TestContext.Current.CancellationToken)).Should().Be("the content");
        handler.Request!.RequestUri.Should().Be(new Uri("https://api4.thetvdb.com/v4/banners/1.jpg"));
    }

    private sealed class RecordingHandler : HttpMessageHandler
    {
        private HttpStatusCode status = HttpStatusCode.OK;
        private string body = "{}";

        public HttpRequestMessage? Request { get; private set; }

        public string? RequestBody { get; private set; }

        public void Respond(HttpStatusCode responseStatus, string responseBody)
        {
            status = responseStatus;
            body = responseBody;
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Request = request;
            RequestBody = request.Content == null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        }
    }
}
