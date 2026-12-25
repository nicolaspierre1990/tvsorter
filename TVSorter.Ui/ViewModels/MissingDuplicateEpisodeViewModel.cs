using Microsoft.Extensions.Logging;
using ReactiveUI;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using TVSorter.Files;
using TVSorter.Model;
using TVSorter.Storage;
using TVSorter.Ui.Models;

namespace TVSorter.Ui.ViewModels;

/// <summary>
///     View model for the missing / duplicate episodes tab.
/// </summary>
public class MissingDuplicateEpisodeViewModel : ViewModelBase
{
    private static readonly DateTime UnknownAirDate = new(1970, 1, 1);

    private readonly ILogger<MissingDuplicateEpisodeViewModel> _logger;
    private readonly IStorageProvider _storageProvider;
    private readonly IFileSearch _fileSearch;

    private ObservableCollection<EpisodeTreeNode> _shows = [];
    private int _episodeCount;
    private bool _hideNotYetAired;
    private bool _hideSeason0;
    private bool _hidePart2;
    private bool _hideLocked;
    private bool _hideMissingSeasons;

    public ICommand RefreshFileCountsCommand { get; }
    public ICommand SearchMissingEpisodesCommand { get; }
    public ICommand SearchDuplicateEpisodesCommand { get; }

    /// <summary>
    ///     Gets the search results, grouped by show and then by season.
    /// </summary>
    public ObservableCollection<EpisodeTreeNode> Shows
    {
        get => _shows;
        private set => this.RaiseAndSetIfChanged(ref _shows, value);
    }

    /// <summary>
    ///     Gets the number of episodes in the search results.
    /// </summary>
    public int EpisodeCount
    {
        get => _episodeCount;
        private set => this.RaiseAndSetIfChanged(ref _episodeCount, value);
    }

    public bool HideNotYetAired
    {
        get => _hideNotYetAired;
        set => this.RaiseAndSetIfChanged(ref _hideNotYetAired, value);
    }

    public bool HideSeason0
    {
        get => _hideSeason0;
        set => this.RaiseAndSetIfChanged(ref _hideSeason0, value);
    }

    public bool HidePart2
    {
        get => _hidePart2;
        set => this.RaiseAndSetIfChanged(ref _hidePart2, value);
    }

    public bool HideLocked
    {
        get => _hideLocked;
        set => this.RaiseAndSetIfChanged(ref _hideLocked, value);
    }

    public bool HideMissingSeasons
    {
        get => _hideMissingSeasons;
        set => this.RaiseAndSetIfChanged(ref _hideMissingSeasons, value);
    }

    public MissingDuplicateEpisodeViewModel(
        ILogger<MissingDuplicateEpisodeViewModel> logger,
        IStorageProvider storageProvider,
        IFileSearch fileSearch)
    {
        _logger = logger;
        _storageProvider = storageProvider;
        _fileSearch = fileSearch;

        RefreshFileCountsCommand = ReactiveCommand.CreateFromTask(RefreshFileCountsAsync);
        SearchMissingEpisodesCommand = ReactiveCommand.CreateFromTask(SearchMissingEpisodesAsync);
        SearchDuplicateEpisodesCommand = ReactiveCommand.CreateFromTask(SearchDuplicateEpisodesAsync);
    }

    public override Task InitializeView(CancellationToken cancellationToken)
    {
        var settings = _storageProvider.MissingEpisodeSettings;
        HideNotYetAired = settings.HideNotYetAired;
        HideSeason0 = settings.HideSeason0;
        HidePart2 = settings.HidePart2;
        HideLocked = settings.HideLocked;
        HideMissingSeasons = settings.HideMissingSeasons;

        return Task.CompletedTask;
    }

    private Task RefreshFileCountsAsync() => RunBusyAsync(
        "Refreshing episode counts",
        () => Task.Run(_fileSearch.RefreshFileCounts),
        "An error occurred while refreshing the file counts.");

    private Task SearchDuplicateEpisodesAsync() => RunBusyAsync(
        "Searching for duplicate episodes",
        async () => SetEpisodes(await Task.Run(() => SortEpisodes(_storageProvider.GetDuplicateEpisodes()))),
        "An error occurred while searching for duplicate episodes.");

    private Task SearchMissingEpisodesAsync() => RunBusyAsync(
        "Searching for missing episodes",
        async () =>
        {
            var settings = _storageProvider.MissingEpisodeSettings;
            settings.HideNotYetAired = HideNotYetAired;
            settings.HideSeason0 = HideSeason0;
            settings.HidePart2 = HidePart2;
            settings.HideLocked = HideLocked;
            settings.HideMissingSeasons = HideMissingSeasons;

            SetEpisodes(await Task.Run(() =>
            {
                _storageProvider.SaveMissingEpisodeSettings();
                return SortEpisodes(FilterMissingEpisodes(_storageProvider.GetMissingEpisodes().ToList(), settings));
            }));
        },
        "An error occurred while searching for missing episodes.");

    private async Task RunBusyAsync(string title, Func<Task> action, string errorMessage)
    {
        try
        {
            SetIsBusy(true, title);
            await action();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "{Message}", errorMessage);
            Logger.OnLogMessage(this, errorMessage, LogType.Error);
        }
        finally
        {
            SetIsBusy(false);
        }
    }

    private void SetEpisodes(List<Episode> episodes)
    {
        Shows = new ObservableCollection<EpisodeTreeNode>(BuildTree(episodes));
        EpisodeCount = episodes.Count;
    }

    private static IEnumerable<Episode> FilterMissingEpisodes(List<Episode> missingEpisodes, MissingEpisodeSettings settings)
    {
        IEnumerable<Episode> episodes = missingEpisodes;

        if (settings.HideMissingSeasons)
        {
            // A season is entirely missing when all of the show's episodes for that season are missing.
            var entireSeasonsMissing = missingEpisodes
                .GroupBy(x => (x.Show, x.SeasonNumber))
                .Where(season => season.Count() == season.Key.Show.Episodes.Count(x => x.SeasonNumber == season.Key.SeasonNumber))
                .SelectMany(season => season)
                .ToHashSet();

            episodes = episodes.Where(ep => !entireSeasonsMissing.Contains(ep));
        }

        if (settings.HideNotYetAired)
        {
            episodes = episodes.Where(ep => ep.FirstAir < DateTime.Today && ep.FirstAir != UnknownAirDate);
        }

        if (settings.HideSeason0)
        {
            episodes = episodes.Where(ep => ep.SeasonNumber != 0);
        }

        if (settings.HidePart2)
        {
            episodes = episodes.Where(ep => ep.Name?.EndsWith("(2)", StringComparison.Ordinal) != true);
        }

        if (settings.HideLocked)
        {
            episodes = episodes.Where(ep => !ep.Show.Locked);
        }

        return episodes;
    }

    private static List<Episode> SortEpisodes(IEnumerable<Episode> episodes) => episodes
        .OrderBy(x => x.Show.Name)
        .ThenBy(x => x.SeasonNumber)
        .ThenBy(x => x.EpisodeNumber)
        .ToList();

    private static IEnumerable<EpisodeTreeNode> BuildTree(IEnumerable<Episode> episodes) =>
        from show in episodes.GroupBy(x => x.Show)
        select new EpisodeTreeNode(
            show.Key.Name,
            from season in show.GroupBy(x => x.SeasonNumber)
            select new EpisodeTreeNode(
                $"Season {season.Key}",
                season.Select(x => new EpisodeTreeNode($"{x.EpisodeNumber} - {x.Name}"))));
}
