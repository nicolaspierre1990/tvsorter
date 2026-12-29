// --------------------------------------------------------------------------------------------------------------------
// <copyright company="TVSorter" file="ITvShowRepository.cs">
//   2025 - Andrew Jackson & Nicolas Pierre
// </copyright>
// <summary>
//   The interface for the TV Show Repository.
// </summary>
// --------------------------------------------------------------------------------------------------------------------

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TVSorter.Model;

namespace TVSorter.Repository;

/// <summary>
///     The interface for the TV show repository.
/// </summary>
public interface ITvShowRepository
{
    /// <summary>
    ///     Raised when a new TV Show is added.
    /// </summary>
    event EventHandler<TvShowEventArgs> TvShowAdded;

    /// <summary>
    ///     Raised when an existing TV show is changed.
    /// </summary>
    event EventHandler<TvShowEventArgs> TvShowChanged;

    /// <summary>
    ///     Raised when a TV show is removed.
    /// </summary>
    event EventHandler<TvShowEventArgs> TvShowRemoved;

    /// <summary>
    ///     Deletes the specified show.
    /// </summary>
    /// <param name="show">The show to delete.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    Task DeleteAsync(TvShow show, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Creates a TV show from the specified search result TV show.
    /// </summary>
    /// <param name="searchResult">The search result.</param>
    /// <returns>A TV show object derived from the search result.</returns>
    TvShow FromSearchResult(TvShow searchResult);

    /// <summary>
    ///     Gets a collection of all the TV Shows.
    /// </summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The collection of TV shows.</returns>
    Task<List<TvShow>> GetTvShowsAsync(CancellationToken cancellationToken = default);

    /// <summary>
    ///     Puts the stored values back into the specified show, dropping its unsaved changes.
    /// </summary>
    /// <param name="show">The show to revert.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>True if the show was reverted, false if it is not in the storage.</returns>
    Task<bool> RevertAsync(TvShow show, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Saves the specified TV Show.
    /// </summary>
    /// <param name="show">The show to save.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    Task SaveAsync(TvShow show, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Searches for shows with the specified name.
    /// </summary>
    /// <param name="name">The name of the show to search.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The collection of search results.</returns>
    Task<List<TvShow>> SearchShowAsync(string name, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Updates the data of the specified show.
    /// </summary>
    /// <param name="show">The show to update.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The updated show.</returns>
    Task<TvShow> UpdateAsync(TvShow show, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Updates the specified collection of show's data.
    /// </summary>
    /// <param name="shows">The collection of shows to update.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    Task UpdateShowsAsync(IList<TvShow> shows, CancellationToken cancellationToken = default);
}
