using Microsoft.Extensions.Logging;
using ReactiveUI;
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
using TVSorter.Ui.Models;
using TVSorter.Ui.Services;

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
    public ICommand DeleteFilesCommand { get; set; }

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
        DeleteFilesCommand = ReactiveCommand.CreateFromTask(DeleteFilesAsync, anyChecked);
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
            // Off the UI thread, it checks whether each destination file exists.
            var items = await Task.Run(() => FomatFileResults(_fileSearch.Results).ToList(), cts.Token);
            FileResults = new ObservableCollection<FileResultItem>(items);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "An error occurred while scanning folders.");
        }
        finally
        {
            SetIsBusy(false);
        }
    }

    /// <summary>
    ///     Deletes the checked source files, after confirmation. Meant for files that turn out to
    ///     be duplicates of an episode that is already sorted.
    /// </summary>
    private async Task DeleteFilesAsync()
    {
        const int MaxListedFiles = 10;

        var items = FileResults.Where(x => x.IsChecked).ToList();
        if (items.Count == 0)
        {
            return;
        }

        var names = items.Take(MaxListedFiles).Select(x => x.FileResult.InputFile.Name).ToList();
        if (items.Count > MaxListedFiles)
        {
            names.Add($"... and {items.Count - MaxListedFiles} more");
        }

        var what = items.Count == 1 ? "this file" : $"these {items.Count} files";
        var message = FileRecycler.CanRecycle
            ? $"Send {what} to the Recycle Bin?\n\n{string.Join("\n", names)}\n\n" +
              "Files on a drive without a Recycle Bin, such as most network shares, are deleted permanently."
            : $"Permanently delete {what}?\n\n{string.Join("\n", names)}";

        if (!await App.ConfirmAsync("Delete Files", message, "Delete"))
        {
            return;
        }

        try
        {
            SetIsBusy(true, "Deleting files");

            var deleted = 0;
            for (var i = 0; i < items.Count; i++)
            {
                var item = items[i];
                var file = item.FileResult.InputFile;
                ReportProgress(i, items.Count, file.Name);

                try
                {
                    await Task.Run(() => FileRecycler.Delete(file.FullName));
                }
                catch (Exception ex)
                {
                    // The file stays in the list, so it is clear which ones are left.
                    _logger.LogError(ex, "Unable to delete {FileName}", file.Name);
                    continue;
                }

                item.PropertyChanged -= OnFileResultItemChanged;
                FileResults.Remove(item);
                _fileSearch.Results.Remove(item.FileResult);
                deleted++;
                _logger.LogInformation("Deleted {FileName}", file.Name);
            }

            if (deleted != items.Count)
            {
                _logger.LogWarning("Deleted {DeletedCount} of {FileCount} files.", deleted, items.Count);
            }
        }
        finally
        {
            UpdateCounts();
            SetIsBusy(false);
        }
    }

    private async Task SetEpisodeAsync()
    {
        var checkedItems = FileResults.Where(x => x.IsChecked).ToList();
        if (checkedItems.Count != 1)
        {
            _logger.LogWarning("Check exactly one file to set its episode.");
            return;
        }

        var item = checkedItems[0];
        var show = item.FileResult.Show;
        if (show == null)
        {
            _logger.LogWarning("Set the show of {FileName} before setting its episode.", item.FileResult.InputFile.Name);
            return;
        }

        if (show.Episodes == null || show.Episodes.Count == 0)
        {
            _logger.LogWarning("{ShowName} has no episodes. Update the show first.", show.Name);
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
        await RefreshItemAsync(item);
    }

    /// <summary>
    ///     Updates a row after the show or the episode of its file was changed.
    /// </summary>
    private async Task RefreshItemAsync(FileResultItem item)
    {
        item.DestinationPath = _fileResultManager.FormatOutputPath(item.FileResult);
        item.Refresh();

        // Off the UI thread, the destination can be on a slow network drive.
        item.DestinationExists = await Task.Run(() => DestinationExists(item.FileResult));
    }

    private bool DestinationExists(FileResult fileResult)
    {
        try
        {
            return _fileManager.DestinationExists(fileResult);
        }
        catch (Exception ex)
        {
            // For example a destination directory that isn't set or can't be reached.
            _logger.LogDebug(ex, "Unable to check the destination of {FileName}", fileResult.InputFile.Name);
            return false;
        }
    }

    private async Task SetShowAsync()
    {
        var viewModel = App.GetRequiredService<SelectShowViewModel>();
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
                await RefreshItemAsync(fileResult);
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
            yield return new FileResultItem(result, _fileResultManager.FormatOutputPath(result), DestinationExists(result));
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
        const int MaxListedFiles = 10;

        var items = FileResults.Where(x => x.IsChecked).ToList();

        // Checked again now, the destination can have changed since the scan.
        var existing = await Task.Run(() => items.Where(x => DestinationExists(x.FileResult)).ToList());
        foreach (var item in items)
        {
            item.DestinationExists = existing.Contains(item);
        }

        if (existing.Count > 0)
        {
            var paths = existing.Take(MaxListedFiles).Select(x => x.DestinationPath ?? string.Empty).ToList();
            if (existing.Count > MaxListedFiles)
            {
                paths.Add($"... and {existing.Count - MaxListedFiles} more");
            }

            var what = existing.Count == 1
                ? "The destination file of 1 checked file already exists"
                : $"The destination files of {existing.Count} checked files already exist";
            var message = $"{what}:\n\n{string.Join("\n", paths)}\n\n" +
                          "Overwrite replaces them, the files that are there now are deleted permanently. " +
                          "Cancel sorts nothing, so you can uncheck or delete the duplicates first.";

            if (!await App.ConfirmAsync("Destination Already Exists", message, "Overwrite"))
            {
                return;
            }
        }

        try
        {
            SetIsBusy(true, "Moving files");

            // Only overwrites when it was just confirmed.
            var overwrite = existing.Count > 0;
            await Task.Run(() => _fileManager.MoveFile(items.Select(i => i.FileResult), overwrite));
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
