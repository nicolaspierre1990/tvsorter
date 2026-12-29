using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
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
[Collection(DataDirectoryCollection.Name)]
public sealed class SQLiteProviderTests : IDisposable
{
    private readonly TestDataDirectory directories = new();

    private readonly List<TvSorterDbContext> contexts = [];

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        contexts.ForEach(x => x.Dispose());
        directories.Dispose();
    }

    /// <summary>
    ///     Creates a provider and a settings repository, each with a context of its own, as the
    ///     application registers them.
    /// </summary>
    private async Task<(SQLiteProvider Provider, SettingsRepository Repository)> CreateProviderAsync()
    {
        var providerContext = new TvSorterDbContext();
        var repositoryContext = new TvSorterDbContext();
        contexts.AddRange([providerContext, repositoryContext]);

        var repository = new SettingsRepository(repositoryContext);
        var provider = new SQLiteProvider(providerContext, repository, NullLogger<SQLiteProvider>.Instance);
        await provider.InitialiseAsync(Token);
        return (provider, repository);
    }

    private static TvShow CreateShow(int id, string name, params int[] fileCounts) => new()
    {
        TvdbId = id,
        Name = name,
        FolderName = name,
        AlternateNames = [],
        Banner = string.Empty,
        CustomFormat = string.Empty,
        CustomDestinationDir = string.Empty,
        LastUpdated = new DateTime(2024, 1, 1),
        Episodes = fileCounts
            .Select((count, index) => new Episode
            {
                TvdbId = $"{id}-{index + 1}",
                ShowId = id,
                SeasonNumber = 1,
                EpisodeNumber = index + 1,
                Name = $"Episode {index + 1}",
                FirstAir = new DateTime(2024, 1, index + 1),
                FileCount = count,
            })
            .ToList(),
    };

    [Fact]
    public async Task InitialisingCreatesTheDatabaseWithDefaultSettings()
    {
        File.Exists(AppPaths.DatabaseFile).Should().BeFalse();

        var (provider, repository) = await CreateProviderAsync();

        File.Exists(AppPaths.DatabaseFile).Should().BeTrue();
        provider.IsAvailable.Should().BeTrue();
        provider.Settings.Should().BeEquivalentTo(Settings.GetDefault());
        provider.MissingEpisodeSettings.Should().BeEquivalentTo(MissingEpisodeSettings.GetDefault());

        // The defaults were saved.
        (await repository.LoadSettingsAsync<Settings>(Settings.SETTING_NAME, Token)).Should().NotBeNull();
        (await repository.LoadSettingsAsync<Settings>("No such setting", Token)).Should().BeNull();

        // A second time changes nothing.
        var settings = provider.Settings;
        await provider.InitialiseAsync(Token);
        provider.Settings.Should().BeSameAs(settings);
    }

    [Fact]
    public async Task SettingsSavedThroughTheRepositoryReachTheProvider()
    {
        var (provider, repository) = await CreateProviderAsync();

        var changed = Settings.GetDefault();
        changed.SourceDirectory = @"X:\New Source";
        changed.RecurseSubdirectories = !provider.Settings.RecurseSubdirectories;

        await repository.SaveSettingsAsync(
            new Setting { SettingName = Settings.SETTING_NAME, SettingValue = JsonSerializer.Serialize(changed) },
            Token);

        provider.Settings.SourceDirectory.Should().Be(@"X:\New Source");
        provider.Settings.RecurseSubdirectories.Should().Be(changed.RecurseSubdirectories);

        // Saving through the provider afterwards must not bring the old settings back.
        await provider.SaveSettingsAsync(Token);
        var stored = await repository.LoadSettingsAsync<Settings>(Settings.SETTING_NAME, Token);
        stored.SourceDirectory.Should().Be(@"X:\New Source");
    }

    [Fact]
    public async Task MissingEpisodeSettingsSavedThroughTheRepositoryReachTheProvider()
    {
        var (provider, repository) = await CreateProviderAsync();
        var changed = new MissingEpisodeSettings { HideLocked = !provider.MissingEpisodeSettings.HideLocked };

        await repository.SaveSettingsAsync(
            new Setting { SettingName = MissingEpisodeSettings.SETTING_NAME, SettingValue = JsonSerializer.Serialize(changed) },
            Token);

        provider.MissingEpisodeSettings.HideLocked.Should().Be(changed.HideLocked);
    }

    [Fact]
    public async Task RevertingAShowDropsItsUnsavedChangesAndRaisesThem()
    {
        var (provider, _) = await CreateProviderAsync();
        var show = CreateShow(1, "Alpha", 1);
        show.AlternateNames = ["Stored"];
        await provider.SaveShowAsync(show, Token);

        show.FolderName = "Changed";
        show.Locked = true;
        show.AlternateNames = ["Stored", "Added"];

        var raised = new List<string>();
        show.PropertyChanged += (_, e) => raised.Add(e.PropertyName);
        (await provider.RevertShowAsync(show, Token)).Should().BeTrue();

        show.FolderName.Should().Be("Alpha");
        show.Locked.Should().BeFalse();
        show.AlternateNames.Should().Equal("Stored");
        show.Episodes.Should().HaveCount(1);
        raised.Should().Contain([nameof(TvShow.FolderName), nameof(TvShow.Locked), nameof(TvShow.AlternateNames)]);

        // A show that isn't stored has nothing to go back to.
        (await provider.RevertShowAsync(CreateShow(2, "Beta"), Token)).Should().BeFalse();
    }

    [Fact]
    public async Task SettingsAreKeptAcrossProviders()
    {
        var (provider, _) = await CreateProviderAsync();
        provider.Settings.SourceDirectory = @"X:\Source";
        provider.MissingEpisodeSettings.HideSeason0 = !provider.MissingEpisodeSettings.HideSeason0;
        var hideSeason0 = provider.MissingEpisodeSettings.HideSeason0;

        await provider.SaveSettingsAsync(Token);
        await provider.SaveMissingEpisodeSettingsAsync(Token);

        var (second, _) = await CreateProviderAsync();
        second.Settings.SourceDirectory.Should().Be(@"X:\Source");
        second.MissingEpisodeSettings.HideSeason0.Should().Be(hideSeason0);
    }

    [Fact]
    public async Task ShowsAreSavedLoadedAndRemoved()
    {
        var (provider, _) = await CreateProviderAsync();
        var added = new List<string>();
        var changed = new List<string>();
        var removed = new List<string>();
        provider.TvShowAdded += (_, e) => added.Add(e.TvShow.Name);
        provider.TvShowChanged += (_, e) => changed.Add(e.TvShow.Name);
        provider.TvShowRemoved += (_, e) => removed.Add(e.TvShow.Name);

        var zulu = CreateShow(1, "Zulu", 0, 0);
        await provider.SaveShowAsync(zulu, Token);
        await provider.SaveShowsAsync([CreateShow(2, "Alpha", 0), CreateShow(3, "Mike")], Token);
        added.Should().Equal("Zulu", "Alpha", "Mike");

        // Saving a show that is there saves its changes.
        zulu.Locked = true;
        await provider.SaveShowAsync(zulu, Token);
        changed.Should().Equal("Zulu");

        // Read with another provider, so from the database and not from what this one still holds.
        var (reader, _) = await CreateProviderAsync();
        var shows = await reader.LoadTvShowsAsync(Token);
        shows.Select(x => x.Name).Should().Equal("Alpha", "Mike", "Zulu");
        shows[2].Locked.Should().BeTrue();
        shows[2].Episodes.Should().HaveCount(2);
        shows[2].Episodes.Select(x => x.Name).Should().BeEquivalentTo("Episode 1", "Episode 2");

        await provider.RemoveShowAsync(zulu, Token);
        removed.Should().Equal("Zulu");

        var (afterRemoval, _) = await CreateProviderAsync();
        (await afterRemoval.LoadTvShowsAsync(Token)).Select(x => x.Name).Should().Equal("Alpha", "Mike");
    }

    [Fact]
    public async Task ShowsAreSavedAndRemovedWithoutAnyoneListening()
    {
        var (provider, _) = await CreateProviderAsync();
        var show = CreateShow(1, "Alpha", 0);

        await provider.SaveShowAsync(show, Token);
        show.Locked = true;
        await provider.SaveShowAsync(show, Token);
        (await provider.LoadTvShowsAsync(Token)).Should().ContainSingle().Which.Locked.Should().BeTrue();

        await provider.RemoveShowAsync(show, Token);
        (await provider.LoadTvShowsAsync(Token)).Should().BeEmpty();
    }

    [Fact]
    public async Task ASettingThatIsNotThereYetIsAdded()
    {
        await CreateProviderAsync();
        var context = new TvSorterDbContext();
        contexts.Add(context);
        var repository = new SettingsRepository(context);

        // Nobody listens to this repository.
        await repository.SaveSettingsAsync(
            new Setting { SettingName = "Another", SettingValue = JsonSerializer.Serialize(new MissingEpisodeSettings { HidePart2 = true }) },
            Token);

        var (_, reader) = await CreateProviderAsync();
        (await reader.LoadSettingsAsync<MissingEpisodeSettings>("Another", Token)).HidePart2.Should().BeTrue();
    }

    [Fact]
    public void TheDesignTimeFactoryCreatesAContextOnTheDataDirectory()
    {
        using var context = new TvSorterDbContextFactory().CreateDbContext([]);

        context.Database.GetConnectionString().Should().Contain(AppPaths.DatabaseFile);
    }

    [Fact]
    public async Task MissingEpisodesHaveNoFileAndDuplicatesMoreThanOne()
    {
        var (provider, _) = await CreateProviderAsync();
        await provider.SaveShowAsync(CreateShow(1, "Alpha", 0, 1, 2, 3), Token);

        var missing = await provider.GetMissingEpisodesAsync(Token);
        var duplicates = await provider.GetDuplicateEpisodesAsync(Token);

        missing.Select(x => x.EpisodeNumber).Should().Equal(1);
        duplicates.Select(x => x.EpisodeNumber).Should().BeEquivalentTo([3, 4]);
    }

    [Fact]
    public async Task AnEpisodeIsUpdatedOrAdded()
    {
        var (provider, _) = await CreateProviderAsync();
        var show = CreateShow(1, "Alpha", 0);
        await provider.SaveShowAsync(show, Token);

        // One that is there.
        show.Episodes[0].FileCount = 5;
        await provider.SaveEpisodeAsync(show.Episodes[0], Token);

        // One that is new.
        await provider.SaveEpisodeAsync(
            new Episode
            {
                TvdbId = "1-2",
                ShowId = 1,
                SeasonNumber = 1,
                EpisodeNumber = 2,
                Name = "Episode 2",
                FirstAir = new DateTime(2024, 1, 2),
            },
            Token);

        var (reader, _) = await CreateProviderAsync();
        var episodes = (await reader.LoadTvShowsAsync(Token)).Single().Episodes.OrderBy(x => x.EpisodeNumber).ToList();
        episodes.Select(x => x.Name).Should().Equal("Episode 1", "Episode 2");
        episodes[0].FileCount.Should().Be(5);
    }
}
