// --------------------------------------------------------------------------------------------------------------------
// <copyright file="IStorageProvider.cs" company="TVSorter">
//   2025 - Andrew Jackson & Nicolas Pierre
// </copyright>
// <summary>
//   Represents an object that can provide storage for the program.
// </summary>
// --------------------------------------------------------------------------------------------------------------------

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TVSorter.Model;

namespace TVSorter.Storage;

/// <summary>
///     Represents an object that can provide storage for the program.
/// </summary>
public interface IStorageProvider
{
    /// <summary>
    ///     Gets a value indicating whether the provider is initialised, see <see cref="InitialiseAsync" />.
    /// </summary>
    bool IsAvailable { get; }

    /// <summary>
    ///     Gets the settings. They are loaded by <see cref="InitialiseAsync" />.
    /// </summary>
    Settings Settings { get; }

    /// <summary>
    ///     Gets the missing episode settings. They are loaded by <see cref="InitialiseAsync" />.
    /// </summary>
    MissingEpisodeSettings MissingEpisodeSettings { get; }

    /// <summary>
    ///     Occurs when a show is added.
    /// </summary>
    event EventHandler<TvShowEventArgs> TvShowAdded;

    /// <summary>
    ///     Occurs when a show changes.
    /// </summary>
    event EventHandler<TvShowEventArgs> TvShowChanged;

    /// <summary>
    ///     Occurs when a show is removed.
    /// </summary>
    event EventHandler<TvShowEventArgs> TvShowRemoved;

    /// <summary>
    ///     Prepares the storage and loads the settings. To be awaited once at startup, before anything
    ///     else uses the provider. Calling it again does nothing.
    /// </summary>
    Task InitialiseAsync(CancellationToken cancellationToken = default);

    /// <summary>
    ///     Gets the episodes that have more than one file.
    /// </summary>
    Task<List<Episode>> GetDuplicateEpisodesAsync(CancellationToken cancellationToken = default);

    /// <summary>
    ///     Gets the episodes that have no file.
    /// </summary>
    Task<List<Episode>> GetMissingEpisodesAsync(CancellationToken cancellationToken = default);

    /// <summary>
    ///     Loads the settings again, into <see cref="Settings" /> and <see cref="MissingEpisodeSettings" />.
    /// </summary>
    Task<Settings> LoadSettingsAsync(CancellationToken cancellationToken = default);

    /// <summary>
    ///     Loads all the shows with their episodes, ordered by name.
    /// </summary>
    Task<List<TvShow>> LoadTvShowsAsync(CancellationToken cancellationToken = default);

    /// <summary>
    ///     Removes the specified show.
    /// </summary>
    Task RemoveShowAsync(TvShow show, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Puts the stored values back into the specified show, dropping its unsaved changes.
    /// </summary>
    /// <returns>True if the show was reverted, false if it is not in the storage.</returns>
    Task<bool> RevertShowAsync(TvShow show, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Saves the specified episode.
    /// </summary>
    Task SaveEpisodeAsync(Episode episode, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Saves <see cref="MissingEpisodeSettings" />.
    /// </summary>
    Task SaveMissingEpisodeSettingsAsync(CancellationToken cancellationToken = default);

    /// <summary>
    ///     Saves <see cref="Settings" />.
    /// </summary>
    Task SaveSettingsAsync(CancellationToken cancellationToken = default);

    /// <summary>
    ///     Saves the specified show.
    /// </summary>
    Task SaveShowAsync(TvShow show, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Saves the specified shows.
    /// </summary>
    Task SaveShowsAsync(IEnumerable<TvShow> shows, CancellationToken cancellationToken = default);
}
