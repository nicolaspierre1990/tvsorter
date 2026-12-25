using Spectre.Console;
using Spectre.Console.Cli;
using System.ComponentModel;
using TVSorter.Cmd.Infrastructure;
using TVSorter.Files;
using TVSorter.Model;
using TVSorter.Storage;

namespace TVSorter.Cmd.Commands;

/// <summary>
///     Scans the source directory and lists the files it finds. It doesn't move or copy any file.
/// </summary>
[Description("Scans for new episodes and displays the results. Does not move or copy any files.")]
internal class ScanCommand(IFileSearch fileSearch, IFileResultManager fileResultManager, IStorageProvider storageProvider)
    : AsyncCommand<SortSettings>
{
    protected IFileSearch FileSearch { get; } = fileSearch;

    public override async Task<int> ExecuteAsync(CommandContext context, SortSettings settings, CancellationToken cancellationToken)
    {
        await ScanAsync(settings, cancellationToken);
        WriteResults();
        return 0;
    }

    /// <summary>
    ///     Scans the source directory, the results are in <see cref="IFileSearch.Results" />.
    /// </summary>
    protected async Task ScanAsync(SortSettings settings, CancellationToken cancellationToken)
    {
        // Loads the settings that the scan works with.
        await storageProvider.InitialiseAsync(cancellationToken);
        await ConsoleReporter.RunWithProgressAsync(
            "Scanning for files",
            () => FileSearch.SearchAsync(settings.LibrarySubdirectory, cancellationToken));
    }

    /// <summary>
    ///     Scans, then moves or copies every file that was found. The library skips, and logs, the
    ///     files that aren't matched to a show and episode.
    /// </summary>
    /// <param name="settings">The settings of the command.</param>
    /// <param name="title">The name of the sort, for the progress bar.</param>
    /// <param name="sort">Moves or copies the checked results.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    protected async Task<int> ScanAndSortAsync(
        SortSettings settings,
        string title,
        Func<CancellationToken, Task> sort,
        CancellationToken cancellationToken)
    {
        await ScanAsync(settings, cancellationToken);

        var results = FileSearch.Results;
        if (results.Count == 0)
        {
            AnsiConsole.MarkupLine("[yellow]No files found.[/]");
            return 0;
        }

        foreach (var result in results)
        {
            result.Checked = true;
        }

        var sortable = results.Count(x => !x.Incomplete);
        await ConsoleReporter.RunWithProgressAsync(title, () => sort(cancellationToken));

        AnsiConsole.MarkupLine($"Done: {sortable} of {results.Count} files were matched to a show and episode.");
        return 0;
    }

    /// <summary>
    ///     Writes the scan results as a table.
    /// </summary>
    protected void WriteResults()
    {
        var results = FileSearch.Results;
        if (results.Count == 0)
        {
            AnsiConsole.MarkupLine("[yellow]No files found.[/]");
            return;
        }

        var table = new Table()
            .Border(TableBorder.Rounded)
            .AddColumn("File")
            .AddColumn("Show")
            .AddColumn(new TableColumn("Season").RightAligned())
            .AddColumn(new TableColumn("Episode").RightAligned())
            .AddColumn("Episode name")
            .AddColumn("Destination");

        foreach (var result in results)
        {
            // An incomplete match has no show or no episode, it can't be sorted.
            var style = result.Incomplete ? "yellow" : "default";
            table.AddRow(
                Cell(result.InputFile.Name, style),
                Cell(result.Show?.Name ?? result.ShowName, style),
                Cell(result.Episode?.SeasonNumber.ToString(), style),
                Cell(result.Episode?.EpisodeNumber.ToString(), style),
                Cell(result.Episode?.Name, style),
                Cell(Destination(result), style));
        }

        AnsiConsole.Write(table);

        var incomplete = results.Count(x => x.Incomplete);
        AnsiConsole.MarkupLine(
            incomplete == 0
                ? $"{results.Count} files, all matched."
                : $"{results.Count} files, [yellow]{incomplete} not matched to a show and episode[/].");
    }

    private string Destination(FileResult result)
        => result.Incomplete ? string.Empty : fileResultManager.FormatOutputPath(result);

    private static Markup Cell(string? text, string style) => new($"[{style}]{Markup.Escape(text ?? string.Empty)}[/]");
}
