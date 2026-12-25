using Spectre.Console.Cli;
using System.ComponentModel;
using TVSorter.Files;

namespace TVSorter.Cmd.Commands;

/// <summary>
///     Scans the source directory and moves the matched files to their destination.
/// </summary>
[Description("Moves the files in the source directory to the destination directory.")]
internal sealed class MoveCommand(IFileSearch fileSearch, IFileResultManager fileResultManager)
    : ScanCommand(fileSearch, fileResultManager)
{
    public override int Execute(CommandContext context, SortSettings settings, CancellationToken cancellationToken)
        => ScanAndSort(settings, "Moving files", FileSearch.Move);
}

/// <summary>
///     Scans the source directory and copies the matched files to their destination.
/// </summary>
[Description("Copies the files in the source directory to the destination directory.")]
internal sealed class CopyCommand(IFileSearch fileSearch, IFileResultManager fileResultManager)
    : ScanCommand(fileSearch, fileResultManager)
{
    public override int Execute(CommandContext context, SortSettings settings, CancellationToken cancellationToken)
        => ScanAndSort(settings, "Copying files", FileSearch.Copy);
}
