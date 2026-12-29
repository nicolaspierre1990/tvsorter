using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using Avalonia.Media.Imaging;
using Microsoft.Extensions.Logging;
using ReactiveUI;
using TVSorter.Model;
using TVSorter.Repository;
using TVSorter.Ui.Services;

namespace TVSorter.Ui.ViewModels;

public class ShowsViewModel : ViewModelBase
{
    private readonly ILogger<ShowsViewModel> _logger;
    private readonly ITvShowRepository _showRepository;
    private ObservableCollection<TvShow> _shows = [];
    private ObservableCollection<TvShow> _allShows = [];
    private TvShow? _selectedShow;
    private Bitmap? _selectedShowImage;
    private bool _isPosterLoading;
    private bool _isPosterMissing;
    private string? _filterText;
    private string? _selectedAlternateName;
    private readonly ISettingsRepository _settingsRepository;
    private readonly PosterService _posterService;
    private CancellationTokenSource? _posterCancellation;
    private Settings _sorterSettings = new Settings();

    public ShowsViewModel(ILogger<ShowsViewModel> logger, ITvShowRepository tvShowRepository, ISettingsRepository settingsRepository, PosterService posterService)
    {
        _logger = logger;
        _showRepository = tvShowRepository;
        _settingsRepository = settingsRepository;
        _posterService = posterService;
        _settingsRepository.SettingsUpdated += OnSettingsUpdated;

        // Follows the lock of the selected show too, which can change while it is selected.
        var canChange = this.WhenAnyValue(x => x.SelectedShow, x => x.SelectedShow!.Locked,
            (TvShow? show, bool locked) => show != null && !locked);

        AddShowCommand = ReactiveCommand.Create(ExecuteAddShowAsync);
        UpdateAllCommand = ReactiveCommand.CreateFromTask(ExecuteUpdateAllAsync);
        SaveShowCommand = ReactiveCommand.CreateFromTask(ExecuteSaveShowAsync, 
            this.WhenAnyValue(x => x.SelectedShow, (TvShow? show) => show != null));
        UpdateShowCommand = ReactiveCommand.CreateFromTask(ExecuteUpdateShowAsync, canChange);
        DeleteCommand = ReactiveCommand.CreateFromTask(ExecuteDeleteShowAsync, canChange);
        ImportShowsCommand = ReactiveCommand.CreateFromTask(ExecuteImportShowsAsync);
        CustomFormatBuilderCommand = ReactiveCommand.CreateFromTask(OpenCustomFormatBuilderAsync,
            this.WhenAnyValue(x => x.SelectedShow, (TvShow? show) => show != null));
        ToggleLockCommand = ReactiveCommand.Create(ToggleLock,
            this.WhenAnyValue(x => x.SelectedShow, (TvShow? show) => show != null));
        AddAlternateNameCommand = ReactiveCommand.CreateFromTask(AddAlternateNameAsync, canChange);
        RemoveAlternateNameCommand = ReactiveCommand.Create(RemoveAlternateName,
            this.WhenAnyValue(x => x.SelectedAlternateName, x => x.SelectedShow, x => x.SelectedShow!.Locked,
                (string? name, TvShow? show, bool locked) => name != null && show != null && !locked));
        ResetLastUpdatedCommand = ReactiveCommand.CreateFromTask(ResetLastUpdatedAsync, canChange);
        RevertShowCommand = ReactiveCommand.CreateFromTask(RevertShowAsync,
            this.WhenAnyValue(x => x.SelectedShow, (TvShow? show) => show != null));
        ViewShowDetailsCommand = ReactiveCommand.CreateFromTask(ShowDetailDialogAsync,
            this.WhenAnyValue(x => x.SelectedShow, (TvShow? show) => show != null));
    }

    public override async Task InitializeView(CancellationToken cancellationToken)
    {
        SetIsBusy(true);

        await LoadShowsAsync(cancellationToken);

        SetIsBusy(false);
    }

    public ICommand AddShowCommand { get; }
    public ICommand UpdateAllCommand { get; }
    public ICommand SaveShowCommand { get; }
    public ICommand UpdateShowCommand { get; }
    public ICommand ImportShowsCommand { get; }
    public ICommand DeleteCommand { get; }
    public ICommand ToggleLockCommand { get; }
    public ICommand CustomFormatBuilderCommand { get; }

    public ICommand ViewShowDetailsCommand { get; }
    public ICommand AddAlternateNameCommand { get; }
    public ICommand RemoveAlternateNameCommand { get; }
    public ICommand ResetLastUpdatedCommand { get; }
    public ICommand RevertShowCommand { get; }

    /// <summary>
    ///     Gets the destination directories to choose from: those of the settings, and the one of
    ///     the selected show if the settings no longer have it.
    /// </summary>
    public ObservableCollection<string> CustomDestinations { get; } = [];

    public TvShow? SelectedShow
    {
        get => _selectedShow;
        set
        {
            this.RaiseAndSetIfChanged(ref _selectedShow, value);
            SelectedAlternateName = null;
            RefreshCustomDestinations();
            _ = LoadSelectedShowImageAsync();
        }
    }

    /// <summary>
    ///     Gets or sets the custom destination directory of the selected show.
    /// </summary>
    public string? SelectedCustomDestination
    {
        get => string.IsNullOrEmpty(SelectedShow?.CustomDestinationDir) ? null : SelectedShow.CustomDestinationDir;
        set
        {
            // The dropdown clears its selection when its list changes, that must not reach the show.
            if (SelectedShow == null || string.IsNullOrEmpty(value))
            {
                return;
            }

            SelectedShow.CustomDestinationDir = value;
            this.RaisePropertyChanged();
        }
    }

    public Bitmap? SelectedShowImage
    {
        get => _selectedShowImage;
        private set => this.RaiseAndSetIfChanged(ref _selectedShowImage, value);
    }

    /// <summary>
    ///     Gets a value indicating whether the poster of the selected show is being looked up or downloaded.
    /// </summary>
    public bool IsPosterLoading
    {
        get => _isPosterLoading;
        private set => this.RaiseAndSetIfChanged(ref _isPosterLoading, value);
    }

    /// <summary>
    ///     Gets a value indicating whether the selected show turned out to have no poster to show.
    /// </summary>
    public bool IsPosterMissing
    {
        get => _isPosterMissing;
        private set => this.RaiseAndSetIfChanged(ref _isPosterMissing, value);
    }

    public string? FilterText
    {
        get => _filterText;
        set
        {
            this.RaiseAndSetIfChanged(ref _filterText, value);
            ApplyFilter();
        }
    }

    public string? SelectedAlternateName
    {
        get => _selectedAlternateName;
        set
        {
            this.RaiseAndSetIfChanged(ref _selectedAlternateName, value);
        }
    }

    private void ApplyFilter()
    {
        if (string.IsNullOrWhiteSpace(FilterText))
        {
            Shows = new ObservableCollection<TvShow>(_allShows);
        }
        else
        {
            var filtered = _allShows.Where(s =>
                s.Name.Contains(FilterText, StringComparison.OrdinalIgnoreCase) ||
                (s.FolderName?.Contains(FilterText, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (s.AlternateNames?.Any(n => n.Contains(FilterText, StringComparison.OrdinalIgnoreCase)) ?? false)
            );
            Shows = new ObservableCollection<TvShow>(filtered);
        }
    }

    public ObservableCollection<TvShow> Shows
    {
        get => _shows;
        set => this.RaiseAndSetIfChanged(ref _shows, value);
    }

    private async Task LoadSelectedShowImageAsync()
    {
        // Going through the list doesn't wait for the posters of the shows that were passed.
        _posterCancellation?.Cancel();
        var cancellation = _posterCancellation = new CancellationTokenSource();

        SelectedShowImage = null;
        IsPosterMissing = false;
        var show = SelectedShow;
        IsPosterLoading = show != null;
        if (show == null)
        {
            return;
        }

        var path = await _posterService.GetPosterAsync(show, cancellation.Token);
        if (cancellation.IsCancellationRequested)
        {
            // The show that was selected since has its own state.
            return;
        }

        if (path != null)
        {
            try
            {
                SelectedShowImage = new Bitmap(path);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to load image from {ImagePath}", path);
            }
        }

        IsPosterLoading = false;
        IsPosterMissing = SelectedShowImage == null;
    }

    private async Task OpenCustomFormatBuilderAsync()
    {
        var show = SelectedShow;
        if (show == null)
        {
            return;
        }

        // A show without a custom format yet starts from the default one.
        var current = string.IsNullOrEmpty(show.CustomFormat) ? _sorterSettings.DefaultOutputFormat : show.CustomFormat;
        var format = await FormatBuilderViewModel.ShowAsync(current);
        if (format != null)
        {
            show.CustomFormat = format;
        }
    }

    private void OnSettingsUpdated(object? sender, SettingsEventArgs e)
    {
        // The settings of the missing episode search are saved through the same repository.
        if (e.Settings.SettingName != Settings.SETTING_NAME)
        {
            return;
        }

        _sorterSettings = JsonSerializer.Deserialize<Settings>(e.Settings.SettingValue) ?? throw new InvalidOperationException("Failed to deserialize settings.");
        RefreshCustomDestinations();
    }

    /// <summary>
    ///     Brings the destination dropdown up to date. The list is changed in place, and only loses
    ///     directories once the new one is selected, so the dropdown never drops its selection.
    /// </summary>
    private void RefreshCustomDestinations()
    {
        var directories = new List<string>(_sorterSettings.DestinationDirectories ?? []);
        var current = SelectedCustomDestination;
        if (current != null && !directories.Contains(current))
        {
            directories.Add(current);
        }

        foreach (var directory in directories.Except(CustomDestinations).ToList())
        {
            CustomDestinations.Add(directory);
        }

        this.RaisePropertyChanged(nameof(SelectedCustomDestination));

        foreach (var directory in CustomDestinations.Except(directories).ToList())
        {
            CustomDestinations.Remove(directory);
        }
    }

    private async Task AddAlternateNameAsync()
    {
        var show = SelectedShow;
        if (show == null)
        {
            return;
        }

        var name = (await App.InputAsync("Add Alternate Name", $"Enter another name for {show.Name}:"))?.Trim();
        var names = show.AlternateNames ?? [];
        if (string.IsNullOrEmpty(name) || names.Contains(name, StringComparer.OrdinalIgnoreCase))
        {
            return;
        }

        // A new list, so the view is notified. As the other show options, it is kept once the show is saved.
        show.AlternateNames = [.. names, name];
    }

    private void RemoveAlternateName()
    {
        var name = SelectedAlternateName;
        if (SelectedShow?.AlternateNames == null || name == null)
        {
            return;
        }

        SelectedShow.AlternateNames = SelectedShow.AlternateNames.Where(x => x != name).ToList();
        SelectedAlternateName = null;
    }

    private async Task ResetLastUpdatedAsync()
    {
        var show = SelectedShow;
        if (show == null)
        {
            return;
        }

        var previous = show.LastUpdated;
        try
        {
            show.LastUpdated = DateTime.MinValue;
            await _showRepository.SaveAsync(show);
            _logger.LogInformation("Reset the last updated time of {ShowName}", show.Name);
        }
        catch (Exception ex)
        {
            show.LastUpdated = previous;
            _logger.LogError(ex, "Failed to reset the last updated time of {ShowName}", show.Name);
        }
    }

    private async Task RevertShowAsync()
    {
        var show = SelectedShow;
        if (show == null)
        {
            return;
        }

        try
        {
            if (await _showRepository.RevertAsync(show))
            {
                RefreshCustomDestinations();
                _logger.LogInformation("Reverted the unsaved changes of {ShowName}", show.Name);
            }
            else
            {
                _logger.LogWarning("{ShowName} can't be reverted, it is not in the database", show.Name);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to revert show: {ShowName}", show.Name);
        }
    }

    /// <summary>
    ///     Gets the show directories in all the destination directories, each name once.
    /// </summary>
    private List<string> GetShowDirectories()
    {
        var destinations = new[] { _sorterSettings.DefaultDestinationDirectory }
            .Concat(_sorterSettings.DestinationDirectories ?? [])
            .Where(x => !string.IsNullOrEmpty(x))
            .Distinct(StringComparer.OrdinalIgnoreCase);

        var directories = new List<string>();
        foreach (var destination in destinations)
        {
            // One that can't be read, such as a drive that isn't connected, doesn't stop the others.
            try
            {
                directories.AddRange(Directory.GetDirectories(destination));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                _logger.LogWarning(ex, "Skipping destination directory {Destination}, it can't be read", destination);
            }
        }

        return directories.DistinctBy(x => x.GetLastPathSegment(), StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>
    ///     Saves a show found by the import, unless it is already there under another folder name.
    /// </summary>
    private async Task ImportShowAsync(TvShow show, string folderName)
    {
        if (_allShows.Any(x => x.TvdbId == show.TvdbId))
        {
            _logger.LogInformation("Show already exists in the database: {ShowName}", show.Name);
            return;
        }

        show.FolderName = folderName;
        await _showRepository.SaveAsync(show);
        _allShows.Add(show);
        _logger.LogInformation("Successfully imported show: {ShowName} (ID: {TvdbId})", show.Name, show.TvdbId.ToString());
    }

    private void ToggleLock()
    {
        // As the other show options, the change is kept once the show is saved.
        if (SelectedShow != null)
        {
            SelectedShow.Locked = !SelectedShow.Locked;
        }
    }

    private async Task ExecuteUpdateAllAsync()
    {
        SetIsBusy(true, "Updating all shows");
        try
        {
            _logger.LogInformation("Starting update all shows operation");

            var unlockedShows = _allShows.Where(x => !x.Locked).ToList();
            await Task.Run(() => _showRepository.UpdateShowsAsync(unlockedShows));

            // Reload shows to reflect updates
            var shows = await Task.Run(() => _showRepository.GetTvShowsAsync());
            _allShows = new ObservableCollection<TvShow>(shows);
            ApplyFilter();

            // Refresh selected show if it was updated
            if (SelectedShow != null)
            {
                var updatedShow = _allShows.FirstOrDefault(s => s.TvdbId == SelectedShow.TvdbId);
                if (updatedShow != null)
                {
                    SelectedShow = updatedShow;
                }
            }

            _logger.LogInformation("Successfully updated {Count} shows", unlockedShows.Count);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to update all shows");
        }
        finally
        {
            SetIsBusy(false);
        }
    }

    private async Task ExecuteSaveShowAsync()
    {
        if (SelectedShow == null)
            return;

        SetIsBusy(true);
        try
        {
            _logger.LogInformation("Saving show: {ShowName} (ID: {TvdbId})", 
                SelectedShow.Name, SelectedShow.TvdbId);

            // Save the show (persists current property values)
            await _showRepository.SaveAsync(SelectedShow);

            _logger.LogInformation("Successfully saved show: {ShowName}", SelectedShow.Name);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to save show: {ShowName}", SelectedShow?.Name);
        }
        finally
        {
            SetIsBusy(false);
        }
    }

    private async Task ExecuteImportShowsAsync()
    {
        SetIsBusy(true, "Importing shows");

        try
        {
            _logger.LogInformation("Starting import shows operation");

            var shows = await Task.Run(GetShowDirectories);

            var imported = 0;
            foreach (var show in shows)
            {
                var showDirectoryName = PathExtensions.GetLastPathSegment(show);
                ReportProgress(imported++, shows.Count, showDirectoryName);

                if (_allShows.Any(x => showDirectoryName.Equals(x.Name, StringComparison.OrdinalIgnoreCase) ||
                                       showDirectoryName.Equals(x.FolderName, StringComparison.OrdinalIgnoreCase)))
                {
                    _logger.LogInformation("Show already exists in the database: {ShowName}", showDirectoryName);
                    continue;
                }

                var result = await _showRepository.SearchShowAsync(showDirectoryName);

                if (result.Count == 1)
                {
                    await ImportShowAsync(result[0], showDirectoryName);
                }
                else if (result.Count > 1)
                {
                    var selectionViewModel = App.GetRequiredService<AddShowsDialogViewModel>();
                    selectionViewModel.PrepareForSelection(result);

                    var dialogTask = App.ShowDialog(selectionViewModel, $"Select matching show for {showDirectoryName}");
                    if (dialogTask != null)
                    {
                        await dialogTask;
                    }

                    var selectedShow = selectionViewModel.SelectedShow;
                    if (selectedShow != null)
                    {
                        await ImportShowAsync(selectedShow, showDirectoryName);
                    }
                    else
                    {
                        _logger.LogWarning("Multiple matching shows found for directory: {ShowDirectory}", show);
                    }
                }
                else
                {
                    _logger.LogWarning("No matching show found for directory: {ShowDirectory}", show);
                }
            }

            _logger.LogInformation("Successfully completed import shows operation");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to import shows");
        }
        finally
        {
            // Lists what was imported, also when it stopped halfway. The list drops its selection.
            var selected = SelectedShow;
            ApplyFilter();
            SelectedShow = selected;
            SetIsBusy(false);
        }
    }


    private async Task ShowDetailDialogAsync()
    {
        if (SelectedShow == null)
            return;
        
        var viewModel = App.GetRequiredService<ShowDetailDialogViewModel>();
        viewModel.SetShow(SelectedShow);

        var dialogTask = App.ShowDialog(viewModel, string.Format(ShowDetailDialogViewModel.DialogTitle, SelectedShow.Name));
        if (dialogTask != null)
        {
            await dialogTask;
        }
    }

    private async Task ExecuteDeleteShowAsync()
    {
        using var cts = new CancellationTokenSource();

        if (SelectedShow == null || SelectedShow.Locked)
            return;

        var confirmed = await App.ConfirmAsync(
            "Delete Show",
            $"Remove {SelectedShow.Name} and its episode data from TVSorter?\n\nThe show's files on disk are not touched.",
            "Delete");
        if (!confirmed || SelectedShow == null)
            return;

        SetIsBusy(true);
        try
        {
            _logger.LogInformation("Deleting show: {ShowName} (ID: {TvdbId})",
                SelectedShow.Name, SelectedShow.TvdbId);

            await _showRepository.DeleteAsync(SelectedShow, cts.Token);

            await LoadShowsAsync(cts.Token);
        }
        catch(Exception ex)
        {
            _logger.LogError(ex, "Failed to delete show: {ShowName}", SelectedShow?.Name);
        }
        finally
        {
            SetIsBusy(false);
        }
    }

    private async Task ExecuteUpdateShowAsync()
    {
        if (SelectedShow == null || SelectedShow.Locked)
            return;

        SetIsBusy(true, $"Updating {SelectedShow.Name}");
        try
        {
            _logger.LogInformation("Updating show from TVDB: {ShowName} (ID: {TvdbId})", 
                SelectedShow.Name, SelectedShow.TvdbId);

            // Update the show data from TVDB
            var show = SelectedShow;
            await Task.Run(() => _showRepository.UpdateAsync(show));

            // Reload the show from repository to get updated data
            var shows = await Task.Run(() => _showRepository.GetTvShowsAsync());
            var updatedShow = shows.FirstOrDefault(s => s.TvdbId == SelectedShow.TvdbId);

            if (updatedShow != null)
            {
                // Update in _allShows collection
                var indexInAll = _allShows.ToList().FindIndex(s => s.TvdbId == SelectedShow.TvdbId);
                if (indexInAll >= 0)
                {
                    _allShows[indexInAll] = updatedShow;
                }

                // Update in filtered Shows collection
                var indexInFiltered = _shows.ToList().FindIndex(s => s.TvdbId == SelectedShow.TvdbId);
                if (indexInFiltered >= 0)
                {
                    _shows[indexInFiltered] = updatedShow;
                }

                // Update selected show to trigger UI refresh
                SelectedShow = updatedShow;
            }

            _logger.LogInformation("Successfully updated show from TVDB: {ShowName}", updatedShow?.Name ?? SelectedShow.Name);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to update show from TVDB: {ShowName}", SelectedShow?.Name);
        }
        finally
        {
            SetIsBusy(false);
        }
    }

    private async Task ExecuteAddShowAsync()
    {
        var dialogTask = App.ShowDialog(App.GetRequiredService<AddShowsDialogViewModel>(), AddShowsDialogViewModel.DialogTitle);

        if(dialogTask != null)
        {
            await dialogTask;
            // Refresh shows after adding new ones
            SetIsBusy(true);
            var shows = await Task.Run(() => _showRepository.GetTvShowsAsync());
            _allShows = new ObservableCollection<TvShow>(shows);
            ApplyFilter();
            SetIsBusy(false);
        }
    }

    private async Task LoadShowsAsync(CancellationToken cancellationToken)
    {
        var shows = await Task.Run(() => _showRepository.GetTvShowsAsync(cancellationToken), cancellationToken);
        _allShows = new ObservableCollection<TvShow>(shows);
        Shows = new ObservableCollection<TvShow>(shows);
        _sorterSettings = await _settingsRepository.LoadSettingsAsync<Settings>(Settings.SETTING_NAME, cancellationToken) ?? Settings.GetDefault();
        RefreshCustomDestinations();
    }

}

public static class PathExtensions
{
    public static string GetLastPathSegment(this string path)
    {
        string lastPathSegment = path
            .Split(new string[] { @"\" }, StringSplitOptions.RemoveEmptyEntries)
            .LastOrDefault();

        return lastPathSegment;
    }
}