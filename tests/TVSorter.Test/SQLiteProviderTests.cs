using Microsoft.Extensions.Logging.Abstractions;
using System;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using AwesomeAssertions;
using TVSorter.Data;
using TVSorter.Model;
using TVSorter.Repository;
using TVSorter.Storage;
using Xunit;

namespace TVSorter.Test;

/// <summary>
///     Tests the storage provider against a real database, in a folder of its own.
/// </summary>
public sealed class SQLiteProviderTests : IDisposable
{
    private readonly string dataDirectory = Path.Combine(Path.GetTempPath(), "TVSorterTest-" + Guid.NewGuid().ToString("N"));

    private readonly string previousDataDirectory = Environment.GetEnvironmentVariable(AppPaths.DataDirectoryVariable);

    public SQLiteProviderTests() => Environment.SetEnvironmentVariable(AppPaths.DataDirectoryVariable, dataDirectory);

    public void Dispose()
    {
        Environment.SetEnvironmentVariable(AppPaths.DataDirectoryVariable, previousDataDirectory);

        // The connection pool keeps the database file open.
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        Directory.Delete(dataDirectory, true);
    }

    [Fact]
    public async Task SettingsSavedThroughTheRepositoryReachTheProvider()
    {
        // Each with a context of its own, as the application registers them.
        await using var providerContext = new TvSorterDbContext();
        await using var repositoryContext = new TvSorterDbContext();
        var repository = new SettingsRepository(repositoryContext);
        var provider = new SQLiteProvider(providerContext, repository, NullLogger<SQLiteProvider>.Instance);
        await provider.InitialiseAsync(TestContext.Current.CancellationToken);

        var changed = Settings.GetDefault();
        changed.SourceDirectory = @"X:\New Source";
        changed.RecurseSubdirectories = !provider.Settings.RecurseSubdirectories;

        await repository.SaveSettingsAsync(
            new Setting { SettingName = Settings.SETTING_NAME, SettingValue = JsonSerializer.Serialize(changed) }, cancellationToken: TestContext.Current.CancellationToken);

        provider.Settings.SourceDirectory.Should().Be(@"X:\New Source");
        provider.Settings.RecurseSubdirectories.Should().Be(changed.RecurseSubdirectories);

        // Saving through the provider afterwards must not bring the old settings back.
        await provider.SaveSettingsAsync(TestContext.Current.CancellationToken);
        var stored = await repository.LoadSettingsAsync<Settings>(Settings.SETTING_NAME, cancellationToken: TestContext.Current.CancellationToken);
        stored.SourceDirectory.Should().Be(@"X:\New Source");
    }
}
