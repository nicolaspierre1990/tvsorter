using Microsoft.Extensions.DependencyInjection;
using TheTvdbDotNet.Authentication;
using TheTvdbDotNet.Http;
using TheTvdbDotNet.Repositories;

namespace TheTvdbDotNet;

/// <summary>
///     Registers the services of TheTvdbDotNet.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    ///     Adds the TheTVDB client: its authentication, HTTP clients and repositories.
    /// </summary>
    /// <param name="services">The service collection to add to.</param>
    /// <param name="apiKey">The API key to authenticate to TheTVDB with.</param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddTheTvdbDotNet(this IServiceCollection services, string apiKey)
    {
        services.AddSingleton<IAuthenticationToken, AuthenticationToken>();
        services.AddSingleton<IAuthenticator>(provider => new Authenticator(
            provider.GetRequiredService<ITvdbHttpClient>(),
            provider.GetRequiredService<IAuthenticationToken>(),
            apiKey));

        // Created by hand: the class also has a constructor that takes an HttpClient.
        services.AddSingleton<ITvdbHttpClient>(_ => new TvdbHttpClient());
        services.AddSingleton<IAuthenticatedTvdbHttpClient, AuthenticatedTvdbHttpClient>();
        services.AddSingleton<ITvdbBannersHttpClient, TvdbBannersHttpClient>();
        services.AddSingleton<ITvdbSeries, TvdbSeriesRepository>();
        services.AddSingleton<ITvdbSearch, TvdbSearchRepository>();
        services.AddSingleton<ITvdbUpdate, TvdbUpdateRepository>();

        return services;
    }
}
