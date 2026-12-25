using Spectre.Console.Cli;
using System.ComponentModel;

namespace TVSorter.Cmd.Commands;

/// <summary>
///     The settings that all the commands share.
/// </summary>
internal class LogSettings : CommandSettings
{
    [CommandOption("--verbose")]
    [Description("Show all the log messages, not only the warnings and the errors.")]
    public bool Verbose { get; init; }
}
