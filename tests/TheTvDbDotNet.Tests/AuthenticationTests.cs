using System.Text;
using AwesomeAssertions;
using NSubstitute;
using TheTvdbDotNet;
using TheTvdbDotNet.Authentication;
using TheTvdbDotNet.Http;

namespace TheTvDbDotNet.Tests;

public class AuthenticationTokenTests
{
    [Fact]
    public void A_New_Token_Is_Not_Authenticated()
    {
        new AuthenticationToken().IsAuthenticated.Should().BeFalse();
    }

    [Fact]
    public void A_Token_That_Expires_Later_Is_Authenticated()
    {
        var token = new AuthenticationToken();
        var expiry = DateTimeOffset.UtcNow.AddHours(1);

        token.SetToken(TestTokens.Create(expiry));

        token.IsAuthenticated.Should().BeTrue();
        token.Token.Id.Should().Be("user");
        token.Token.ExpiryDateTime.Should().BeCloseTo(expiry.UtcDateTime, TimeSpan.FromSeconds(1));
        token.Token.OriginalIssuedAtDateTime.Should().BeCloseTo(expiry.UtcDateTime.AddDays(-1), TimeSpan.FromSeconds(1));
    }

    /// <summary>
    ///     The payload of a token is base64url without padding, so its length depends on the length of the
    ///     id: every remainder that base64 can have must be read.
    /// </summary>
    [Theory]
    [InlineData("a")]
    [InlineData("ab")]
    [InlineData("abc")]
    public void A_Payload_Of_Any_Length_Is_Read(string id)
    {
        var token = new AuthenticationToken();

        token.SetToken(TestTokens.Create(DateTimeOffset.UtcNow.AddHours(1), id));

        token.Token.Id.Should().Be(id);
    }

    [Fact]
    public void The_Three_Lengths_Of_Id_Give_The_Three_Lengths_Of_Payload()
    {
        // Guards the test above: if the payload changes, the ids must still give every remainder.
        var remainders = new[] { "a", "ab", "abc" }
            .Select(id => TestTokens.Create(DateTimeOffset.UtcNow, id).Split('.')[1].Length % 4);

        remainders.Should().BeEquivalentTo([0, 2, 3]);
    }

    [Fact]
    public void A_Payload_That_Is_Not_Base64_Is_Refused()
    {
        // Five characters: one more than a multiple of four, which base64 never is.
        var setToken = () => new AuthenticationToken().SetToken("header.abcde.signature");

        setToken.Should().Throw<FormatException>();
    }

    [Fact]
    public void An_Expired_Token_Is_Not_Authenticated()
    {
        var token = new AuthenticationToken();

        token.SetToken(TestTokens.Create(DateTimeOffset.UtcNow.AddHours(-1)));

        token.IsAuthenticated.Should().BeFalse();
    }

    [Theory]
    [InlineData("u")]
    [InlineData("us")]
    [InlineData("use")]
    [InlineData("user")]
    public void The_Payload_Is_Decoded_Whatever_Its_Base64_Padding(string id)
    {
        var token = new AuthenticationToken();

        token.SetToken(TestTokens.Create(DateTimeOffset.UtcNow.AddHours(1), id));

        token.Token.Id.Should().Be(id);
    }

    [Fact]
    public void The_Payload_Is_Decoded_As_Base64Url()
    {
        // These characters give + and / in base64, which base64url writes as - and _.
        const string id = "??>>~~";
        var jwt = TestTokens.Create(DateTimeOffset.UtcNow.AddHours(1), id);
        jwt.Split('.')[1].Should().ContainAny("-", "_");

        var token = new AuthenticationToken();
        token.SetToken(jwt);

        token.Token.Id.Should().Be(id);
    }

    [Theory]
    [InlineData("nodots")]
    [InlineData("only.two")]
    [InlineData("one.too.many.parts")]
    public void A_Token_That_Is_Not_Three_Parts_Is_Refused(string jwt)
    {
        var token = new AuthenticationToken();

        var setToken = () => token.SetToken(jwt);

        setToken.Should().Throw<ArgumentException>();
    }
}

public class AuthenticatorTests
{
    private const string ApiKey = "the-api-key";

    private readonly ITvdbHttpClient httpClient = Substitute.For<ITvdbHttpClient>();

    [Fact]
    public async Task It_Does_Not_Log_In_When_Already_Authenticated()
    {
        var token = new AuthenticationToken();
        token.SetToken(TestTokens.Create(DateTimeOffset.UtcNow.AddHours(1)));

        await new Authenticator(httpClient, token, ApiKey).AuthenticateIfNecessaryAsync(TestContext.Current.CancellationToken);

        await httpClient.DidNotReceiveWithAnyArgs().PostResponseAsync<LoginResponse>(default!, default!, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task It_Logs_In_With_The_Api_Key_And_Sets_The_Authorization_Header()
    {
        var jwt = TestTokens.Create(DateTimeOffset.UtcNow.AddHours(1));
        SetLoginResponse(jwt);
        var token = new AuthenticationToken();

        await new Authenticator(httpClient, token, ApiKey).AuthenticateIfNecessaryAsync(TestContext.Current.CancellationToken);

        await httpClient.Received(1).PostResponseAsync<LoginResponse>(
            "login",
            Arg.Is<object>(x => ((LoginRequest)x).ApiKey == ApiKey),
            Arg.Any<CancellationToken>());
        httpClient.Received(1).SetAuthorizationHeader(jwt);
        token.IsAuthenticated.Should().BeTrue();
    }

    [Fact]
    public async Task It_Logs_In_Again_When_The_Token_Has_Expired()
    {
        var token = new AuthenticationToken();
        token.SetToken(TestTokens.Create(DateTimeOffset.UtcNow.AddHours(-1)));
        SetLoginResponse(TestTokens.Create(DateTimeOffset.UtcNow.AddHours(1)));

        await new Authenticator(httpClient, token, ApiKey).AuthenticateIfNecessaryAsync(TestContext.Current.CancellationToken);

        await httpClient.ReceivedWithAnyArgs(1).PostResponseAsync<LoginResponse>(default!, default!, TestContext.Current.CancellationToken);
        token.IsAuthenticated.Should().BeTrue();
    }

    [Fact]
    public async Task It_Fails_When_The_Login_Returns_An_Expired_Token()
    {
        SetLoginResponse(TestTokens.Create(DateTimeOffset.UtcNow.AddHours(-1)));

        var authenticate = () => new Authenticator(httpClient, new AuthenticationToken(), ApiKey).AuthenticateIfNecessaryAsync();

        await authenticate.Should().ThrowAsync<TvdbRequestException>();
        httpClient.DidNotReceiveWithAnyArgs().SetAuthorizationHeader(default!);
    }

    private void SetLoginResponse(string jwt)
        => httpClient.PostResponseAsync<LoginResponse>("login", Arg.Any<object>(), Arg.Any<CancellationToken>())
            .Returns(new LoginResponse { Data = new LoginDataResponse { Token = jwt } });
}

public class AuthenticatedTvdbHttpClientTests
{
    private readonly ITvdbHttpClient httpClient = Substitute.For<ITvdbHttpClient>();
    private readonly IAuthenticator authenticator = Substitute.For<IAuthenticator>();

    [Fact]
    public async Task Get_Authenticates_Before_It_Sends_The_Request()
    {
        httpClient.GetResponseAsync<string>("series/1", Arg.Any<CancellationToken>()).Returns("response");

        var result = await CreateClient().GetAsync<string>(new Request("series/{id}", 1), cancellationToken: TestContext.Current.CancellationToken);

        result.Should().Be("response");
        Received.InOrder(
            () =>
            {
                authenticator.AuthenticateIfNecessaryAsync(Arg.Any<CancellationToken>());
                httpClient.GetResponseAsync<string>("series/1", Arg.Any<CancellationToken>());
            });
    }

    [Fact]
    public async Task Get_Names_The_Request_When_It_Fails()
    {
        var failure = new TvdbRequestException("Not found");
        httpClient.GetResponseAsync<string>("series/1", Arg.Any<CancellationToken>())
            .Returns<string>(_ => throw failure);

        var get = () => CreateClient().GetAsync<string>(new Request("series/{id}", 1));

        var thrown = await get.Should().ThrowAsync<Exception>();
        thrown.Which.Message.Should().Contain("series/1").And.Contain("Not found");
        thrown.Which.InnerException.Should().BeSameAs(failure);
    }

    [Fact]
    public async Task Get_Does_Not_Send_The_Request_When_Authentication_Fails()
    {
        authenticator.AuthenticateIfNecessaryAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromException(new TvdbRequestException("Failed to authenticate")));

        var get = () => CreateClient().GetAsync<string>(new Request("series/{id}", 1));

        await get.Should().ThrowAsync<Exception>();
        await httpClient.DidNotReceiveWithAnyArgs().GetResponseAsync<string>(default!, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Post_Authenticates_And_Sends_The_Data()
    {
        var data = new object();
        httpClient.PostResponseAsync<string>("search", data, Arg.Any<CancellationToken>()).Returns("response");

        var result = await CreateClient().PostAsync<string>(new Request("search"), data, cancellationToken: TestContext.Current.CancellationToken);

        result.Should().Be("response");
        await authenticator.Received(1).AuthenticateIfNecessaryAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_Stream_Is_Requested_After_Authenticating()
    {
        var content = new MemoryStream([1, 2, 3]);
        httpClient.GetStreamAsync("banners/1", Arg.Any<CancellationToken>()).Returns(content);

        var result = await CreateClient().GetStreamAsync(new Request("banners/{id}", 1), TestContext.Current.CancellationToken);

        result.Should().BeSameAs(content);
        Received.InOrder(
            () =>
            {
                authenticator.AuthenticateIfNecessaryAsync(Arg.Any<CancellationToken>());
                httpClient.GetStreamAsync("banners/1", Arg.Any<CancellationToken>());
            });
    }

    private AuthenticatedTvdbHttpClient CreateClient() => new(httpClient, authenticator);
}

/// <summary>
///     Creates tokens shaped like the ones the API returns: three base64url parts, the middle one the payload.
/// </summary>
internal static class TestTokens
{
    public static string Create(DateTimeOffset expiry, string id = "user")
    {
        var payload = $$"""{"exp":{{expiry.ToUnixTimeSeconds()}},"id":"{{id}}","orig_iat":{{expiry.AddDays(-1).ToUnixTimeSeconds()}}}""";
        return $"header.{Base64Url(payload)}.signature";
    }

    private static string Base64Url(string text)
        => Convert.ToBase64String(Encoding.UTF8.GetBytes(text)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
