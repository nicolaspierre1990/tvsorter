// --------------------------------------------------------------------------------------------------------------------
// <copyright company="TVSorter" file="IFileManager.cs">
//   2025 - Andrew Jackson & Nicolas Pierre
// </copyright>
// <summary>
//   The interface for the file manager.
// </summary>
// --------------------------------------------------------------------------------------------------------------------

using System.Collections.Generic;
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
    void CopyFile(IEnumerable<FileResult> files);

    /// <summary>
    ///     Performs a move file operation.
    /// </summary>
    /// <param name="files">
    ///     The files to move.
    /// </param>
    void MoveFile(IEnumerable<FileResult> files);

    /// <summary>
    ///     Checks whether the file that a result would be sorted to already exists.
    ///     A sort skips such a result.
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
