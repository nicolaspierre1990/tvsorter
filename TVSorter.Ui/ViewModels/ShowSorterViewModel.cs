using Microsoft.Extensions.Logging;
using ReactiveUI;
using Splat;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using TVSorter.Files;
using TVSorter.Model;
using TVSorter.Repostitory;
using TVSorter.Ui.Extensions;
using TVSorter.Ui.Models;

namespace TVSorter.Ui.ViewModels;

public class ShowSorterViewModel : ViewModelBase
{
    private readonly ILogger<ShowSorterViewModel> _logger;
    private readonly ISettingsRepository _settingsRepository;
    private readonly IFileSearch _fileSearch;
    private readonly IScanManager _scanManager;
    private readonly IFileResultManager _fileResultManager;
    private readonly IFileManager _fileManager;
    private ObservableCollection<FileResultItem> _fileResults = new ObservableCollection<FileResultItem>();
    private Settings _sorterSettings;
    private int _checkedCount;
    public ICommand ScanFoldersCommand { get; set; }
    public ICommand SortShowsCommand { get; set; }
    public ICommand SetShowCommand { get; set; }
    public ICommand SetEpisodeCommand { get; set; }
    public ICommand SelectAllCommand { get; set; }
    public ICommand UnselectAllCommand { get; set; }

    public ObservableCollection<FileResultItem> FileResults
    {
        get => _fileResults;
        set
        {
            foreach (var item in _fileResults)
            {
                item.PropertyChanged -= OnFileResultItemChanged;
            }

            this.RaiseAndSetIfChanged(ref _fileResults, value);

            foreach (var item in _fileResults)
            {
                item.PropertyChanged += OnFileResultItemChanged;
            }

            UpdateCounts();
        }
    }

    /// <summary>
    ///     Gets the number of checked file results, the commands are enabled from it.
    /// </summary>
    public int CheckedCount
    {
        get => _checkedCount;
        private set => this.RaiseAndSetIfChanged(ref _checkedCount, value);
    }

    /// <summary>
    ///     Gets a value indicating whether the last scan found any files.
    /// </summary>
    public bool HasResults => _fileResults.Count > 0;

    public ShowSorterViewModel(
        ILogger<ShowSorterViewModel> logger,
        ISettingsRepository settingsRepository,
        IFileResultManager fileResultManager,
        IFileManager fileManager,
        IFileSearch fileSearch,
        IScanManager scanManager)
    {
        _logger = logger;
        _settingsRepository = settingsRepository;
        _settingsRepository.SettingsUpdated += async (s, e) => _sorterSettings = JsonSerializer.Deserialize<Settings>(e.Settings.SettingValue) ?? throw new InvalidOperationException("Failed to deserialize settings.");
        _fileSearch = fileSearch;
        _scanManager = scanManager;
        _fileResultManager = fileResultManager;
        _fileManager = fileManager;

        ScanFoldersCommand = ReactiveCommand.CreateFromTask(ScanFoldersAsync);
        // As in the WinForms app: the actions need a checked file, set episode exactly one.
        var anyChecked = this.WhenAnyValue(x => x.CheckedCount, (int count) => count > 0);
        var oneChecked = this.WhenAnyValue(x => x.CheckedCount, (int count) => count == 1);
        var hasResults = this.WhenAnyValue(x => x.HasResults);

        SortShowsCommand = ReactiveCommand.CreateFromTask(SortShowsAsync, anyChecked);
        SelectAllCommand = ReactiveCommand.CreateFromTask(() => ToggleSelect(true), hasResults);
        UnselectAllCommand = ReactiveCommand.CreateFromTask(() => ToggleSelect(false), anyChecked);
        SetShowCommand = ReactiveCommand.CreateFromTask(SetShowAsync, anyChecked);
        SetEpisodeCommand = ReactiveCommand.CreateFromTask(SetEpisodeAsync, oneChecked);
    }


    public override async Task InitializeView(CancellationToken cancellationToken)
    {
        _sorterSettings = await _settingsRepository.LoadSettingsAsync<Settings>(Settings.SETTING_NAME, cancellationToken);
    }

    private void OnFileResultItemChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(FileResultItem.IsChecked))
        {
            UpdateCounts();
        }
    }

    private void UpdateCounts()
    {
        CheckedCount = _fileResults.Count(x => x.IsChecked);
        this.RaisePropertyChanged(nameof(HasResults));
    }

    private async Task ScanFoldersAsync()
    {
        using var cts = new CancellationTokenSource();

        try
        {
            SetIsBusy(true, "Scanning for files");

            await _fileSearch.SearchAsync(string.Empty, cts.Token);
            FileResults = new ObservableCollection<FileResultItem>(FomatFileResults(_fileSearch.Results));
        }
        catch (Exception)
        {
            Logger.OnLogMessage(this, "An error occurred while scanning folders.", LogType.Error);
        }
        finally
        {
            SetIsBusy(false);
        }
    }

    private async Task SetEpisodeAsync()
    {
        var checkedItems = FileResults.Where(x => x.IsChecked).ToList();
        if (checkedItems.Count != 1)
        {
            Logger.OnLogMessage(this, "Check exactly one file to set its episode.", LogType.Warning);
            return;
        }

        var item = checkedItems[0];
        var show = item.FileResult.Show;
        if (show == null)
        {
            Logger.OnLogMessage(this, "Set the show of {0} before setting its episode.", LogType.Warning, item.FileResult.InputFile.Name);
            return;
        }

        if (show.Episodes == null || show.Episodes.Count == 0)
        {
            Logger.OnLogMessage(this, "{0} has no episodes. Update the show first.", LogType.Warning, show.Name);
            return;
        }

        var viewModel = new SetEpisodeViewModel(show, item.FileResult.Episode);
        var task = App.ShowDialog(viewModel, "Set Episode");
        if (task == null)
        {
            return;
        }

        await task;

        var episode = viewModel.SelectedEpisode?.Episode;
        if (!viewModel.Confirmed || episode == null)
        {
            return;
        }

        // Applies to the checked results of the file search, which is only this item.
        _fileSearch.SetEpisode(episode.SeasonNumber, episode.EpisodeNumber);
        item.DestinationPath = _fileResultManager.FormatOutputPath(item.FileResult);
        item.Refresh();
    }

    private async Task SetShowAsync()
    {
        var viewModel = Locator.Current.GetRequiredService<SelectShowViewModel>();
        await viewModel.PrepareAsync();

        try
        {
            var task = App.ShowDialog(viewModel, "Set Show");
            if (task == null)
            {
                return;
            }

            await task;

            // Dismissing the dialog leaves the files as they are.
            var show = viewModel.SelectedShow;
            if (!viewModel.Confirmed || show == null)
            {
                return;
            }

            foreach (var fileResult in FileResults.Where(x => x.IsChecked))
            {
                _scanManager.ResetShow(fileResult.FileResult, show);
                fileResult.DestinationPath = _fileResultManager.FormatOutputPath(fileResult.FileResult);
                fileResult.Refresh();
            }
        }
        finally
        {
            // The dialog's view model is a singleton, don't let this choice bleed into its next use.
            viewModel.Reset();
        }
    }


    private IEnumerable<FileResultItem> FomatFileResults(List<FileResult> fileResults)
    {
        foreach (var result in fileResults)
        {
            yield return new FileResultItem(result, _fileResultManager.FormatOutputPath(result));
        }
    }

    private async Task ToggleSelect(bool isChecked)
    {
        foreach (FileResultItem fileResult in FileResults)
        {
            fileResult.IsChecked = isChecked;
        }
    }

    private async Task SortShowsAsync()
    {
        try
        {
            SetIsBusy(true, "Moving files");

            await Task.Run(() => _fileManager.MoveFile(FileResults.Where(x => x.IsChecked).Select(i => i.FileResult)));
            await ScanFoldersAsync();
        }
        catch (Exception)
        {
            throw;
        }
        finally
        {
            SetIsBusy(false);
        }
    }
}
