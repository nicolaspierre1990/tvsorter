using Spectre.Console;
using Spectre.Console.Cli;
using System.ComponentModel;
using TVSorter.Cmd.Infrastructure;
using TVSorter.Repository;
using TVSorter.Storage;

namespace TVSorter.Cmd.Commands;

/// <summary>
///     Updates the episode data of one show, or of all the unlocked shows.
/// </summary>
[Description("Updates the episode data of a show, or of all the unlocked shows.")]
internal sealed class UpdateCommand(ITvShowRepository tvShowRepository, IStorageProvider storageProvider)
    : AsyncCommand<UpdateCommand.Settings>
{
    internal sealed class Settings : LogSettings
    {
        [CommandArgument(0, "[SHOW]")]
        [Description("The name of the show to update. Without it, all the unlocked shows are updated.")]
        public string? Show { get; init; }
    }

    public override async Task<int> ExecuteAsync(CommandContext context, Settings settings, CancellationToken cancellationToken)
    {
        // Loads the settings that the update works with.
        await storageProvider.InitialiseAsync(cancellationToken);

        var shows = await tvShowRepository.GetTvShowsAsync(cancellationToken);

        if (string.IsNullOrWhiteSpace(settings.Show))
        {
            var unlocked = shows.Where(x => !x.Locked).ToList();
            if (unlocked.Count == 0)
            {
                AnsiConsole.MarkupLine("[yellow]There are no unlocked shows to update.[/]");
                return 0;
            }

            await ConsoleReporter.RunWithProgressAsync(
                "Updating all shows",
                () => tvShowRepository.UpdateShowsAsync(unlocked, cancellationToken));
            AnsiConsole.MarkupLine($"Done: updated {unlocked.Count} shows.");
            return 0;
        }

        var show = shows.FirstOrDefault(x => x.Name.Equals(settings.Show, StringComparison.InvariantCultureIgnoreCase));
        if (show == null)
        {
            AnsiConsole.MarkupLine($"[red]Unrecognised show: {Markup.Escape(settings.Show)}[/]");
            return 1;
        }

        await ConsoleReporter.RunWithProgressAsync(
            $"Updating {show.Name}",
            () => tvShowRepository.UpdateAsync(show, cancellationToken));
        AnsiConsole.MarkupLine($"Done: updated {Markup.Escape(show.Name)}.");
        return 0;
    }
}
