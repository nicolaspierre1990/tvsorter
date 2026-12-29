using Microsoft.Extensions.Logging;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using TVSorter.Data;
using TVSorter.Model;
using TVSorter.Repository;

namespace TVSorter.Storage;

/// <summary>
///     Stores the shows, the episodes and the settings in the SQLite database.
/// </summary>
public class SQLiteProvider : IStorageProvider
{
    private readonly TvSorterDbContext dbContext;

    private readonly ILogger<SQLiteProvider> logger;

    public SQLiteProvider(TvSorterDbContext dbContext, ISettingsRepository settingsRepository, ILogger<SQLiteProvider> logger)
    {
        this.dbContext = dbContext;
        this.logger = logger;

        // The settings are also saved through the repository, by the settings view. That must reach
        // the settings here, which are the ones a scan and a sort work with.
        settingsRepository.SettingsUpdated += OnSettingsUpdated;
    }

    /// <inheritdoc />
    public Settings Settings { get; private set; }

    /// <inheritdoc />
    public MissingEpisodeSettings MissingEpisodeSettings { get; private set; }

    /// <inheritdoc />
    public bool IsAvailable { get; private set; }

    /// <inheritdoc />
    public event EventHandler<TvShowEventArgs> TvShowAdded;

    /// <inheritdoc />
    public event EventHandler<TvShowEventArgs> TvShowChanged;

    /// <inheritdoc />
    public event EventHandler<TvShowEventArgs> TvShowRemoved;

    /// <inheritdoc />
    public async Task InitialiseAsync(CancellationToken cancellationToken = default)
    {
        if (IsAvailable)
        {
            return;
        }

        logger.LogInformation("Initialising dataProvider");
        await dbContext.CreateIfNewAsync(cancellationToken);
        await LoadSettingsAsync(cancellationToken);
        IsAvailable = true;
    }

    /// <inheritdoc />
    public Task<List<Episode>> GetDuplicateEpisodesAsync(CancellationToken cancellationToken = default)
        => GetEpisodesAsync(x => x > 1, cancellationToken);

    /// <inheritdoc />
    public Task<List<Episode>> GetMissingEpisodesAsync(CancellationToken cancellationToken = default)
        => GetEpisodesAsync(x => x == 0, cancellationToken);

    /// <inheritdoc />
    public async Task<Settings> LoadSettingsAsync(CancellationToken cancellationToken = default)
    {
        var missingEpisodeSettings = await FindSettingAsync(MissingEpisodeSettings.SETTING_NAME, cancellationToken);
        if (missingEpisodeSettings == null)
        {
            MissingEpisodeSettings = MissingEpisodeSettings.GetDefault();
            await SaveMissingEpisodeSettingsAsync(cancellationToken);
        }
        else
        {
            MissingEpisodeSettings = JsonSerializer.Deserialize<MissingEpisodeSettings>(missingEpisodeSettings.SettingValue);
        }

        var generalSettings = await FindSettingAsync(Settings.SETTING_NAME, cancellationToken);
        if (generalSettings == null)
        {
            Settings = Settings.GetDefault();
            await SaveSettingsAsync(cancellationToken);
        }
        else
        {
            Settings = JsonSerializer.Deserialize<Settings>(generalSettings.SettingValue);
        }

        return Settings;
    }

    /// <inheritdoc />
    public Task<List<TvShow>> LoadTvShowsAsync(CancellationToken cancellationToken = default)
        => dbContext.TvShows.Include(x => x.Episodes).OrderBy(x => x.Name).ToListAsync(cancellationToken);

    /// <inheritdoc />
    public async Task RemoveShowAsync(TvShow show, CancellationToken cancellationToken = default)
    {
        dbContext.TvShows.Remove(show);
        await dbContext.SaveChangesAsync(cancellationToken);
        OnTvShowRemoved(show);
    }

    /// <inheritdoc />
    public async Task<bool> RevertShowAsync(TvShow show, CancellationToken cancellationToken = default)
    {
        var stored = await dbContext.Entry(show).GetDatabaseValuesAsync(cancellationToken);
        if (stored == null)
        {
            return false;
        }

        // Through the properties: reloading the entry writes the fields, which raises no
        // PropertyChanged, so a view would keep showing the dropped changes.
        foreach (var property in stored.Properties)
        {
            property.PropertyInfo?.SetValue(show, stored[property]);
        }

        return true;
    }

    /// <inheritdoc />
    public async Task SaveEpisodeAsync(Episode episode, CancellationToken cancellationToken = default)
    {
        if (await dbContext.Episodes.AnyAsync(x => x.TvdbId == episode.TvdbId, cancellationToken))
        {
            dbContext.Episodes.Update(episode);
        }
        else
        {
            dbContext.Episodes.Add(episode);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    /// <inheritdoc />
    public Task SaveMissingEpisodeSettingsAsync(CancellationToken cancellationToken = default)
        => SaveSettingAsync(MissingEpisodeSettings.SETTING_NAME, JsonSerializer.Serialize(MissingEpisodeSettings), cancellationToken);

    /// <inheritdoc />
    public Task SaveSettingsAsync(CancellationToken cancellationToken = default)
        => SaveSettingAsync(Settings.SETTING_NAME, JsonSerializer.Serialize(Settings), cancellationToken);

    /// <inheritdoc />
    public async Task SaveShowAsync(TvShow show, CancellationToken cancellationToken = default)
    {
        logger.LogInformation("Saving {ShowName}", show.Name);
        if (await dbContext.TvShows.AnyAsync(x => x.TvdbId == show.TvdbId, cancellationToken))
        {
            // The show is tracked, saving the context saves its changes.
            OnTvShowChanged(show);
        }
        else
        {
            dbContext.TvShows.Add(show);
            OnTvShowAdded(show);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task SaveShowsAsync(IEnumerable<TvShow> shows, CancellationToken cancellationToken = default)
    {
        foreach (var show in shows.ToList())
        {
            await SaveShowAsync(show, cancellationToken);
        }
    }

    private ValueTask<Setting> FindSettingAsync(string name, CancellationToken cancellationToken)
        => dbContext.Settings.FindAsync([name], cancellationToken);

    private async Task SaveSettingAsync(string name, string value, CancellationToken cancellationToken)
    {
        var setting = await FindSettingAsync(name, cancellationToken);
        if (setting == null)
        {
            dbContext.Add(new Setting { SettingName = name, SettingValue = value });
        }
        else
        {
            setting.SettingValue = value;
            dbContext.Update(setting);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private async Task<List<Episode>> GetEpisodesAsync(Func<int, bool> fileCountSelector, CancellationToken cancellationToken)
    {
        var shows = await LoadTvShowsAsync(cancellationToken);
        return shows.SelectMany(x => x.Episodes).Where(x => fileCountSelector(x.FileCount)).ToList();
    }

    /// <summary>
    ///     Takes over settings that were saved through the settings repository. From the saved value
    ///     itself: the repository has a context of its own, the one here would still return what it
    ///     loaded before.
    /// </summary>
    private void OnSettingsUpdated(object sender, SettingsEventArgs e)
    {
        switch (e.Settings.SettingName)
        {
            case Settings.SETTING_NAME:
                Settings = JsonSerializer.Deserialize<Settings>(e.Settings.SettingValue);
                logger.LogDebug("Settings changed, the new ones are in use");
                break;
            case MissingEpisodeSettings.SETTING_NAME:
                MissingEpisodeSettings = JsonSerializer.Deserialize<MissingEpisodeSettings>(e.Settings.SettingValue);
                break;
        }
    }

    private void OnTvShowAdded(TvShow show)
        => TvShowAdded?.Invoke(this, new TvShowEventArgs(show));

    private void OnTvShowChanged(TvShow show)
        => TvShowChanged?.Invoke(this, new TvShowEventArgs(show));

    private void OnTvShowRemoved(TvShow show)
        => TvShowRemoved?.Invoke(this, new TvShowEventArgs(show));
}
