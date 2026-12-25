using ReactiveUI;
using System;
using System.Runtime.InteropServices;
using System.Windows.Input;

namespace TVSorter.Ui.ViewModels;

/// <summary>
///     The view model for the About dialog: the version, the credits and where the data is.
/// </summary>
public class AboutDialogViewModel : ViewModelBase
{
    public const string DialogTitle = "About TVSorter";

    public AboutDialogViewModel()
    {
        CloseCommand = ReactiveCommand.Create(() => { App.CloseDialog(this); });
    }

    public string Version => $"Version {App.CurrentVersion.TrimStart('v')}";

    public string Description =>
        "Sorts the episode files of TV shows into your library, under a name you choose.";

    public string Credits =>
        "The original TVSorter was written by Andrew Jackson. Nicolas Pierre has maintained and updated it from there.";

    public string Copyright => $"© 2012 - {DateTime.Now.Year} Andrew Jackson & Nicolas Pierre";

    public Uri RepositoryUrl { get; } = new("https://github.com/nicolaspierre1990/tvsorter");

    public Uri OriginalRepositoryUrl { get; } = new("https://github.com/a-jackson/tvsorter");

    public Uri TvdbUrl { get; } = new("https://thetvdb.com");

    /// <summary>
    ///     Gets the folder with the database, the show images and the logs.
    /// </summary>
    public string DataDirectory => AppPaths.DataDirectory;

    public string Runtime => RuntimeInformation.FrameworkDescription;

    public ICommand CloseCommand { get; }
}
