using Spectre.Console.Cli;
using System.ComponentModel;
using TVSorter.Files;
using TVSorter.Storage;

namespace TVSorter.Cmd.Commands;

/// <summary>
///     Scans the source directory and moves the matched files to their destination.
/// </summary>
[Description("Moves the files in the source directory to the destination directory.")]
internal sealed class MoveCommand(IFileSearch fileSearch, IFileResultManager fileResultManager, IStorageProvider storageProvider)
    : ScanCommand(fileSearch, fileResultManager, storageProvider)
{
    public override Task<int> ExecuteAsync(CommandContext context, SortSettings settings, CancellationToken cancellationToken)
        => ScanAndSortAsync(settings, "Moving files", FileSearch.MoveAsync, cancellationToken);
}

/// <summary>
///     Scans the source directory and copies the matched files to their destination.
/// </summary>
[Description("Copies the files in the source directory to the destination directory.")]
internal sealed class CopyCommand(IFileSearch fileSearch, IFileResultManager fileResultManager, IStorageProvider storageProvider)
    : ScanCommand(fileSearch, fileResultManager, storageProvider)
{
    public override Task<int> ExecuteAsync(CommandContext context, SortSettings settings, CancellationToken cancellationToken)
        => ScanAndSortAsync(settings, "Copying files", FileSearch.CopyAsync, cancellationToken);
}
