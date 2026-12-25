using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using TheTvdbDotNet;
using TheTvdbDotNet.Authentication;
using TheTvdbDotNet.Http;
using TheTvdbDotNet.Repositories;

namespace TheTvDbDotNet.Tests;

public class ServiceRegistrationTests
{
    [Fact]
    public void The_Services_Of_The_Client_Can_All_Be_Created()
    {
        var services = new ServiceCollection().AddTheTvdbDotNet("an api key");

        // Creating them sends nothing: the client only logs in with its first request.
        using var provider = services.BuildServiceProvider(
            new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });

        provider.GetRequiredService<ITvdbSeries>().Should().BeOfType<TvdbSeriesRepository>();
        provider.GetRequiredService<ITvdbSearch>().Should().BeOfType<TvdbSearchRepository>();
        provider.GetRequiredService<ITvdbUpdate>().Should().BeOfType<TvdbUpdateRepository>();
        provider.GetRequiredService<IAuthenticator>().Should().BeOfType<Authenticator>();
        provider.GetRequiredService<IAuthenticatedTvdbHttpClient>().Should().BeOfType<AuthenticatedTvdbHttpClient>();

        // One client and one token for all of them, so they share the login.
        provider.GetRequiredService<ITvdbHttpClient>().Should().BeSameAs(provider.GetRequiredService<ITvdbHttpClient>());
        provider.GetRequiredService<IAuthenticationToken>().Should().BeSameAs(provider.GetRequiredService<IAuthenticationToken>());
        provider.GetRequiredService<IAuthenticationToken>().IsAuthenticated.Should().BeFalse();
    }
}
