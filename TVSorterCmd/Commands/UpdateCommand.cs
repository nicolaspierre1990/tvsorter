using Spectre.Console;
using Spectre.Console.Cli;
using System.ComponentModel;
using TVSorter.Cmd.Infrastructure;
using TVSorter.Repostitory;

namespace TVSorter.Cmd.Commands;

/// <summary>
///     Updates the episode data of one show, or of all the unlocked shows.
/// </summary>
[Description("Updates the episode data of a show, or of all the unlocked shows.")]
internal sealed class UpdateCommand(ITvShowRepository tvShowRepository) : Command<UpdateCommand.Settings>
{
    internal sealed class Settings : LogSettings
    {
        [CommandArgument(0, "[SHOW]")]
        [Description("The name of the show to update. Without it, all the unlocked shows are updated.")]
        public string? Show { get; init; }
    }

    public override int Execute(CommandContext context, Settings settings, CancellationToken cancellationToken)
    {
        var shows = tvShowRepository.GetTvShows().ToList();

        if (string.IsNullOrWhiteSpace(settings.Show))
        {
            var unlocked = shows.Where(x => !x.Locked).ToList();
            if (unlocked.Count == 0)
            {
                AnsiConsole.MarkupLine("[yellow]There are no unlocked shows to update.[/]");
                return 0;
            }

            ConsoleReporter.RunWithProgress("Updating all shows", () => tvShowRepository.UpdateShows(unlocked));
            AnsiConsole.MarkupLine($"Done: updated {unlocked.Count} shows.");
            return 0;
        }

        var show = shows.FirstOrDefault(x => x.Name.Equals(settings.Show, StringComparison.InvariantCultureIgnoreCase));
        if (show == null)
        {
            AnsiConsole.MarkupLine($"[red]Unrecognised show: {Markup.Escape(settings.Show)}[/]");
            return 1;
        }

        ConsoleReporter.RunWithProgress($"Updating {show.Name}", () => tvShowRepository.Update(show));
        AnsiConsole.MarkupLine($"Done: updated {Markup.Escape(show.Name)}.");
        return 0;
    }
}
