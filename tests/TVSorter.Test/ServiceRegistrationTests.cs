using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System;
using AwesomeAssertions;
using TheTvdbDotNet;
using TVSorter.Data;
using TVSorter.Files;
using TVSorter.Repository;
using TVSorter.Storage;
using Xunit;

namespace TVSorter.Test;

[Collection(DataDirectoryCollection.Name)]
public sealed class ServiceRegistrationTests : IDisposable
{
    private readonly TestDataDirectory directories = new();

    public void Dispose() => directories.Dispose();

    [Fact]
    public void TheServicesOfTheLibraryCanAllBeCreated()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddTheTvdbDotNet("an api key");
        services.AddTvSorterLib();

        // Validating creates nothing yet, but fails for a service with a dependency that is not registered.
        using var provider = services.BuildServiceProvider(
            new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });

        provider.GetRequiredService<IFileSearch>().Should().BeOfType<FileSearch>();
        provider.GetRequiredService<IFileManager>().Should().BeOfType<FileManager>();
        provider.GetRequiredService<IFileResultManager>().Should().BeOfType<FileResultManager>();
        provider.GetRequiredService<IScanManager>().Should().BeSameAs(provider.GetRequiredService<IScanManager>());
        provider.GetRequiredService<ITvShowRepository>().Should().BeOfType<TvShowRepository>();
        provider.GetRequiredService<ISettingsRepository>().Should().BeOfType<SettingsRepository>();
        provider.GetRequiredService<IStorageProvider>().Should().BeOfType<SQLiteProvider>();
        provider.GetRequiredService<IDataProvider>().Should().NotBeNull();

        // Each service that takes the context gets its own.
        provider.GetRequiredService<TvSorterDbContext>().Should().NotBeSameAs(provider.GetRequiredService<TvSorterDbContext>());
    }
}
