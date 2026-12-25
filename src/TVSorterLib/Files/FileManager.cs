// --------------------------------------------------------------------------------------------------------------------
// <copyright company="TVSorter" file="FileManager.cs">
//   2025 - Andrew Jackson & Nicolas Pierre
// </copyright>
// <summary>
//   The file manager.
// </summary>
// --------------------------------------------------------------------------------------------------------------------

using Microsoft.Extensions.Logging;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using TVSorter.Data;
using TVSorter.Model;
using TVSorter.Storage;
using TVSorter.Wrappers;

[assembly: InternalsVisibleTo("TVSorterTest")]

namespace TVSorter.Files;

/// <summary>
///     The file manager.
/// </summary>
/// <remarks>
///     Initialises a new instance of the <see cref="FileManager" /> class. Initialises a new instance of the
///     <see cref="FileManager" /> class.
/// </remarks>
/// <param name="storageProvider">
///     The storage provider.
/// </param>
/// <param name="dataProvider">
///     The data provider.
/// </param>
/// <param name="scanManager">
///     The scan manager.
/// </param>
/// <param name="fileResultManager">
///     The file result manager.
/// </param>
public class FileManager(
    IStorageProvider storageProvider,
    IScanManager scanManager,
    IFileResultManager fileResultManager,
    ILogger<FileManager> logger)
    : IFileManager
{
    private readonly ILogger<FileManager> logger = logger;

    /// <summary>
    ///     The file result manager.
    /// </summary>
    private readonly IFileResultManager fileResultManager = fileResultManager;

    /// <summary>
    ///     A instance of scan manager.
    /// </summary>
    private readonly IScanManager scanManager = scanManager;

    /// <summary>
    ///     The settings.
    /// </summary>
    private Settings settings => storageProvider.Settings;

    /// <summary>
    ///     The storage provider.
    /// </summary>
    private readonly IStorageProvider storageProvider = storageProvider;

    /// <summary>
    ///     Performs a copy file operation.
    /// </summary>
    /// <param name="files">
    ///     The files to copy.
    /// </param>
    public Task CopyFileAsync(IEnumerable<FileResult> files, bool overwrite = false, CancellationToken cancellationToken = default)
    {
        var destination = settings.DefaultDestinationDirectory;
        return ProcessFilesAsync(files, SortType.Copy, new DirectoryInfoWrap(destination), overwrite, cancellationToken);
    }

    /// <inheritdoc />
    public bool DestinationExists(FileResult file)
    {
        if (file.Incomplete)
        {
            return false;
        }

        var destination = GetShowDestination(file, new DirectoryInfoWrap(settings.DefaultDestinationDirectory));
        return fileResultManager.GetFullPath(file, destination).Exists;
    }

    /// <summary>
    ///     Gets the directory a result is sorted into: the custom destination of its show if it has one.
    /// </summary>
    private static IDirectoryInfo GetShowDestination(FileResult file, IDirectoryInfo defaultDestination)
        => file.Show.UseCustomDestination ? file.Show.GetCustomDestinationDirectory() : defaultDestination;

    /// <summary>
    ///     Performs a move file operation on the specified files.
    /// </summary>
    /// <param name="files">
    ///     The files to move.
    /// </param>
    public Task MoveFileAsync(IEnumerable<FileResult> files, bool overwrite = false, CancellationToken cancellationToken = default)
    {
        var destination = settings.DefaultDestinationDirectory;
        return ProcessFilesAsync(files, SortType.Move, new DirectoryInfoWrap(destination), overwrite, cancellationToken);
    }

    /// <summary>
    ///     Processes the specified list of files.
    /// </summary>
    /// <param name="files">
    ///     The list of files to process.
    /// </param>
    /// <param name="type">
    ///     The operation to perform on the files.
    /// </param>
    /// <param name="defaultDestination">
    ///     The destination to process the files into.
    /// </param>
    /// <param name="overwrite">
    ///     Whether to replace a destination file that already exists. Such a file is skipped otherwise.
    /// </param>
    internal async Task ProcessFilesAsync(
        IEnumerable<FileResult> files,
        SortType type,
        IDirectoryInfo defaultDestination,
        bool overwrite = false,
        CancellationToken cancellationToken = default)
    {
        // Materialised to know how many files there are for the progress.
        var fileList = files.ToList();
        var processed = 0;

        foreach (var file in fileList)
        {
            cancellationToken.ThrowIfCancellationRequested();
            TaskProgress.Report(this, processed++, fileList.Count, file.InputFile?.Name);

            if (file.Incomplete)
            {
                logger.LogError("Skipping {FileName}. Not enough information.", file.InputFile.Name.Truncate());
                continue;
            }

            await ProcessFileAsync(type, file, GetShowDestination(file, defaultDestination), overwrite, cancellationToken);
        }

        TaskProgress.Report(this, fileList.Count, fileList.Count);
    }

    /// <summary>
    ///     Deletes the directory that a file was moved out of, if that left it empty. The source
    ///     directory itself is never deleted.
    /// </summary>
    /// <param name="directory">
    ///     The directory the file was in.
    /// </param>
    private void DeleteIfEmpty(IDirectoryInfo directory)
    {
        if (directory != null &&
            directory.GetFiles().Length == 0 &&
            directory.GetDirectories().Length == 0)
        {
            if (!directory.FullName.TrimEnd(Path.DirectorySeparatorChar)
                .Equals(settings.SourceDirectory.TrimEnd(Path.DirectorySeparatorChar)))
            {
                directory.Delete(true);
                logger.LogInformation("Delete directory: {Directory}", directory.FullName.Truncate());
            }
        }
    }

    /// <summary>
    ///     Handles the rename and overwrite of the file.
    /// </summary>
    /// <param name="file">
    ///     The file being processed.
    /// </param>
    /// <param name="destination">
    ///     The destination directory.
    /// </param>
    /// <param name="destinationInfo">
    ///     The destination file.
    /// </param>
    /// <returns>
    ///     A value indicating whether the ProcessFile operation should continue or not.
    /// </returns>
    private async Task<(bool Proceed, IFileInfo DestinationInfo)> HandleRenameAndOverwriteAsync(
        FileResult file,
        IDirectoryInfo destination,
        IFileInfo destinationInfo,
        CancellationToken cancellationToken)
    {
        // If the directory didn't exist then check it for the episode.
        var containsOverwriteKeyword = file.ContainsKeyword(settings.OverwriteKeywords);

        // Rename the file that is already in the destination if it exists under a different name.
        if (settings.RenameIfExists || containsOverwriteKeyword)
        {
            // Get the files that are already in the destination directory.
            var existing = await scanManager.SearchDestinationFolderAsync(destinationInfo.Directory, cancellationToken);
            var results = existing
                .Where(x => x.Episodes != null && !x.Episodes.Where((t, i) => !file.Episodes[i].Equals(t)).Any())
                .ToList();

            // If the episode already exists.
            if (results.Count > 0)
            {
                if (containsOverwriteKeyword)
                {
                    foreach (var result in results)
                    {
                        result.InputFile.Delete();
                        foreach (var episode in result.Episodes)
                        {
                            episode.FileCount--;
                            await storageProvider.SaveEpisodeAsync(episode, cancellationToken);
                        }
                    }
                }
                else if (settings.RenameIfExists &&
                         results[0].InputFile.Extension.Equals(destinationInfo.Extension))
                {
                    // Can't rename more than 1 file to the same thing.
                    // Also don't rename if the file name is already the same.
                    var currentName = results[0].InputFile.Name;
                    var newName = destinationInfo.Name;

                    if (results.Count == 1 && !currentName.Equals(newName))
                    {
                        var originalName = results[0].InputFile.Name;
                        results[0].InputFile.MoveTo(destinationInfo.FullName);
                        logger.LogInformation("Renamed {OldName} to {NewName}", originalName.Truncate(30), destinationInfo.Name.Truncate(30));

                        return (false, destinationInfo);
                    }
                }
            }

            // Refresh the destination info as it may have changed.
            destinationInfo = fileResultManager.GetFullPath(file, destination);
        }

        return (true, destinationInfo);
    }

    /// <summary>
    ///     Processes a single file.
    /// </summary>
    /// <param name="type">
    ///     The sort type to use.
    /// </param>
    /// <param name="file">
    ///     The file to process.
    /// </param>
    /// <param name="destination">
    ///     The destination to process the files to.
    /// </param>
    /// <param name="overwrite">
    ///     Whether to replace the destination file if it already exists.
    /// </param>
    private async Task ProcessFileAsync(
        SortType type,
        FileResult file,
        IDirectoryInfo destination,
        bool overwrite,
        CancellationToken cancellationToken)
    {
        string originalFileName = file.InputFile.Name;
        var destinationInfo = fileResultManager.GetFullPath(file, destination);
        if (destinationInfo.Directory != null && !destinationInfo.Directory.Exists)
        {
            destinationInfo.Directory.Create();
        }
        else
        {
            (var proceed, destinationInfo) = await HandleRenameAndOverwriteAsync(file, destination, destinationInfo, cancellationToken);
            if (!proceed)
            {
                return;
            }
        }

        var replaced = false;
        if (destinationInfo.Exists)
        {
            if (!overwrite)
            {
                logger.LogInformation("Skipping {FileName}. Already exists.", destinationInfo.Name.Truncate());
                return;
            }

            // The source can already be the destination, when the source directory is also a destination.
            if (string.Equals(destinationInfo.FullName, file.InputFile.FullName, System.StringComparison.OrdinalIgnoreCase))
            {
                logger.LogInformation("Skipping {FileName}. Already in place.", destinationInfo.Name.Truncate());
                return;
            }

            destinationInfo.Delete();
            replaced = true;
            logger.LogWarning("Replacing {FileName}. It already existed.", destinationInfo.Name.Truncate());
        }

        switch (type)
        {
            case SortType.Move:
                // Before the move: after it the file is in its destination, and so is its directory.
                var sourceDirectory = file.InputFile.Directory;
                file.InputFile.MoveTo(destinationInfo.FullName);
                logger.LogInformation("Moved {FileName}", originalFileName.Truncate());
                if (settings.DeleteEmptySubdirectories)
                {
                    DeleteIfEmpty(sourceDirectory);
                }

                break;
            case SortType.Copy:
                file.InputFile.CopyTo(destinationInfo.FullName);
                logger.LogInformation("Copied {FileName}", file.InputFile.Name.Truncate());
                break;
        }

        foreach (var episode in file.Episodes)
        {
            episode.OriginalFileName = originalFileName;

            // A replaced file was already counted.
            if (!replaced)
            {
                episode.FileCount++;
            }

            await storageProvider.SaveEpisodeAsync(episode, cancellationToken);
        }
    }

    /// <summary>
    ///     The types of sorting operations possible.
    /// </summary>
    internal enum SortType
    {
        /// <summary>
        ///     Indicates a move operation.
        /// </summary>
        Move,

        /// <summary>
        ///     Indicates a copy operation.
        /// </summary>
        Copy,
    }
}
