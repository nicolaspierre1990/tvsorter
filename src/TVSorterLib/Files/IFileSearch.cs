// --------------------------------------------------------------------------------------------------------------------
// <copyright company="TVSorter" file="IFileSearch.cs">
//   2025 - Andrew Jackson & Nicolas Pierre
// </copyright>
// <summary>
//   The interface for the file searcher.
// </summary>
// --------------------------------------------------------------------------------------------------------------------

using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TVSorter.Model;

namespace TVSorter.Files;

/// <summary>
///     The interface for the file searcher.
/// </summary>
public interface IFileSearch
{
    /// <summary>
    ///     Gets the result of the search.
    /// </summary>
    List<FileResult> Results { get; }

    /// <summary>
    ///     Copies the checked file results.
    /// </summary>
    /// <param name="cancellationToken">
    ///     The cancellation token.
    /// </param>
    Task CopyAsync(CancellationToken cancellationToken = default);

    /// <summary>
    ///     Moves the checked file results.
    /// </summary>
    /// <param name="cancellationToken">
    ///     The cancellation token.
    /// </param>
    Task MoveAsync(CancellationToken cancellationToken = default);

    /// <summary>
    ///     Refreshes the file counts of the episodes.
    /// </summary>
    /// <param name="cancellationToken">
    ///     The cancellation token.
    /// </param>
    Task RefreshFileCountsAsync(CancellationToken cancellationToken = default);

    /// <summary>
    ///     Performs a search.
    /// </summary>
    /// <param name="subDirectory">
    ///     The sub directory to search.
    /// </param>
    /// <param name="cancellationToken">
    ///     The cancellation token.
    /// </param>
    Task SearchAsync(string subDirectory, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Sets the episode of the checked results.
    /// </summary>
    /// <param name="seasonNumber">
    ///     The season number.
    /// </param>
    /// <param name="episodeNumber">
    ///     The episode number.
    /// </param>
    void SetEpisode(int seasonNumber, int episodeNumber);

    /// <summary>
    ///     Sets the show of the checked results.
    /// </summary>
    /// <param name="show">
    ///     The show to set them to.
    /// </param>
    void SetShow(TvShow show);
}
