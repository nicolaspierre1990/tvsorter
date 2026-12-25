// --------------------------------------------------------------------------------------------------------------------
// <copyright company="TVSorter" file="IFileManager.cs">
//   2025 - Andrew Jackson & Nicolas Pierre
// </copyright>
// <summary>
//   The interface for the file manager.
// </summary>
// --------------------------------------------------------------------------------------------------------------------

using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TVSorter.Model;

namespace TVSorter.Files;

/// <summary>
///     The interface for the file manager.
/// </summary>
public interface IFileManager
{
    /// <summary>
    ///     Performs a copy file operation.
    /// </summary>
    /// <param name="files">
    ///     The files to copy.
    /// </param>
    /// <param name="overwrite">
    ///     Whether to replace a destination file that already exists. Such a file is skipped otherwise.
    /// </param>
    /// <param name="cancellationToken">
    ///     The cancellation token.
    /// </param>
    Task CopyFileAsync(IEnumerable<FileResult> files, bool overwrite = false, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Performs a move file operation.
    /// </summary>
    /// <param name="files">
    ///     The files to move.
    /// </param>
    /// <param name="overwrite">
    ///     Whether to replace a destination file that already exists. Such a file is skipped otherwise.
    /// </param>
    /// <param name="cancellationToken">
    ///     The cancellation token.
    /// </param>
    Task MoveFileAsync(IEnumerable<FileResult> files, bool overwrite = false, CancellationToken cancellationToken = default);

    /// <summary>
    ///     Checks whether the file that a result would be sorted to already exists.
    ///     A sort skips such a result, unless it is told to overwrite.
    /// </summary>
    /// <param name="file">
    ///     The result to check.
    /// </param>
    /// <returns>
    ///     True if the destination file exists. False if it doesn't, or if the result has no show
    ///     or episode and so no destination.
    /// </returns>
    bool DestinationExists(FileResult file);
}
