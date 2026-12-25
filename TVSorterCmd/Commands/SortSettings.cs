using Spectre.Console.Cli;
using System.ComponentModel;

namespace TVSorter.Cmd.Commands;

/// <summary>
///     The settings of the commands that scan the source directory.
/// </summary>
internal class SortSettings : LogSettings
{
    [CommandOption("-s|--subdirectory <NAME>")]
    [Description("Only scan this subdirectory of the source directory.")]
    public string? Subdirectory { get; init; }

    /// <summary>
    ///     Gets the subdirectory as the library takes it: with a leading separator, null for the whole source directory.
    /// </summary>
    public string? LibrarySubdirectory
    {
        get
        {
            var name = Subdirectory?.Trim(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar, ' ');
            return string.IsNullOrEmpty(name) ? null : Path.DirectorySeparatorChar + name;
        }
    }
}
