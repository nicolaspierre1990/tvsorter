using ReactiveUI;
using Splat;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Input;
using TVSorter.Files;
using TVSorter.Model;
using TVSorter.Ui.Extensions;

namespace TVSorter.Ui.ViewModels;

/// <summary>
///     The view model for the dialog that builds an output format string from its tokens.
///     Created per use, see <see cref="ShowAsync" />.
/// </summary>
public class FormatBuilderViewModel : ViewModelBase
{
    private const string SpaceSeparator = "[space]";

    private readonly IFileResultManager _fileResultManager;
    private readonly FileResult _exampleResult = FileResult.Example;
    private string _formatString = string.Empty;
    private string _example = string.Empty;
    private string _selectedSeparator = SpaceSeparator;
    private decimal? _digits = 1;
    private string _dateFormat = "yyyy-MM-dd";
    private string _dateExample = string.Empty;

    public FormatBuilderViewModel(string? currentFormat, IFileResultManager fileResultManager)
    {
        _fileResultManager = fileResultManager;

        AddShowNameCommand = ReactiveCommand.Create(() => Append("{SName(" + Separator + ")}"));
        AddFolderNameCommand = ReactiveCommand.Create(() => Append("{FName}"));
        AddEpisodeNameCommand = ReactiveCommand.Create(() => Append("{EName(" + Separator + ")}"));
        AddSeasonNumberCommand = ReactiveCommand.Create(() => Append("{SNum(" + DigitCount + ")}"));
        AddEpisodeNumberCommand = ReactiveCommand.Create(() => Append("{ENum(" + DigitCount + ")}"));
        AddDateCommand = ReactiveCommand.Create(() => Append("{Date(" + DateFormat + ")}"));
        AddDirectoryCommand = ReactiveCommand.Create(() => Append(Path.DirectorySeparatorChar.ToString()));
        AddFileExtensionCommand = ReactiveCommand.Create(() => Append("{Ext}"));
        ConfirmCommand = ReactiveCommand.Create(() =>
        {
            Confirmed = true;
            App.CloseDialog(this, true);
        });
        CancelCommand = ReactiveCommand.Create(() => { App.CloseDialog(this, false); });

        FormatString = currentFormat ?? string.Empty;
        UpdateExample();
        UpdateDateExample();
    }

    public ICommand AddShowNameCommand { get; }
    public ICommand AddFolderNameCommand { get; }
    public ICommand AddEpisodeNameCommand { get; }
    public ICommand AddSeasonNumberCommand { get; }
    public ICommand AddEpisodeNumberCommand { get; }
    public ICommand AddDateCommand { get; }
    public ICommand AddDirectoryCommand { get; }
    public ICommand AddFileExtensionCommand { get; }
    public ICommand ConfirmCommand { get; }
    public ICommand CancelCommand { get; }

    public IReadOnlyList<string> Separators { get; } = [SpaceSeparator, ".", "-", "_"];

    /// <summary>
    ///     Gets a value indicating whether the dialog was confirmed rather than dismissed.
    /// </summary>
    public bool Confirmed { get; private set; }

    public string FormatString
    {
        get => _formatString;
        set
        {
            this.RaiseAndSetIfChanged(ref _formatString, value ?? string.Empty);
            UpdateExample();
        }
    }

    /// <summary>
    ///     Gets the output path of an example episode for the current format string.
    /// </summary>
    public string Example
    {
        get => _example;
        private set => this.RaiseAndSetIfChanged(ref _example, value);
    }

    /// <summary>
    ///     Gets or sets the word separator used by the show and episode name tokens.
    /// </summary>
    public string SelectedSeparator
    {
        get => _selectedSeparator;
        set => this.RaiseAndSetIfChanged(ref _selectedSeparator, value);
    }

    /// <summary>
    ///     Gets or sets the minimum number of digits used by the season and episode number tokens.
    /// </summary>
    public decimal? Digits
    {
        get => _digits;
        set => this.RaiseAndSetIfChanged(ref _digits, value);
    }

    public string DateFormat
    {
        get => _dateFormat;
        set
        {
            this.RaiseAndSetIfChanged(ref _dateFormat, value ?? string.Empty);
            UpdateDateExample();
        }
    }

    public string DateExample
    {
        get => _dateExample;
        private set => this.RaiseAndSetIfChanged(ref _dateExample, value);
    }

    private string Separator => SelectedSeparator == SpaceSeparator ? " " : SelectedSeparator;

    private int DigitCount => (int)Math.Clamp(Digits ?? 1, 1, 10);

    /// <summary>
    ///     Shows the format builder for a format string.
    /// </summary>
    /// <returns>The new format string, or null if the dialog was dismissed.</returns>
    public static async Task<string?> ShowAsync(string? currentFormat)
    {
        var viewModel = new FormatBuilderViewModel(
            currentFormat,
            Locator.Current.GetRequiredService<IFileResultManager>());
        var task = App.ShowDialog(viewModel, "Format Builder");
        if (task == null)
        {
            return null;
        }

        await task;
        return viewModel.Confirmed ? viewModel.FormatString : null;
    }

    private void Append(string token) => FormatString += token;

    private void UpdateExample()
    {
        try
        {
            Example = _fileResultManager.FormatOutputPath(_exampleResult, FormatString);
        }
        catch
        {
            Example = "Error";
        }
    }

    private void UpdateDateExample()
    {
        try
        {
            DateExample = DateTime.Today.ToString(DateFormat);
        }
        catch
        {
            DateExample = "Error";
        }
    }
}
