using Avalonia.Media.Imaging;
using Microsoft.Extensions.Logging;
using ReactiveUI;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Input;
using TVSorter.Model;

namespace TVSorter.Ui.ViewModels;

/// <summary>
///     An episode row of the show details dialog.
/// </summary>
public class EpisodeDetail(Episode episode)
{
    /// <summary>
    ///     The first air date the data provider gives an episode whose air date it doesn't know.
    /// </summary>
    private static readonly DateTime UnknownAirDate = new(1970, 1, 1);

    private readonly bool _airDateKnown = episode.FirstAir > UnknownAirDate;

    public int Season { get; } = episode.SeasonNumber;

    public int Number { get; } = episode.EpisodeNumber;

    public string Name { get; } = episode.Name ?? string.Empty;

    /// <summary>
    ///     Gets the first air date, empty when the data provider doesn't know it.
    /// </summary>
    public string FirstAired => _airDateKnown ? episode.FirstAir.ToString("yyyy-MM-dd") : string.Empty;

    public bool NotYetAired { get; } = episode.FirstAir.Date > DateTime.Today;

    public int FileCount { get; } = episode.FileCount;

    /// <summary>
    ///     Gets a value indicating whether the episode has aired but has no file.
    /// </summary>
    public bool IsMissing => FileCount == 0 && _airDateKnown && !NotYetAired;

    public bool IsDuplicate => FileCount > 1;
}

/// <summary>
///     A season of the show details dialog, or all of them when <see cref="Number" /> is null.
/// </summary>
public class SeasonDetail(int? number, IReadOnlyList<EpisodeDetail> episodes)
{
    public int? Number { get; } = number;

    public IReadOnlyList<EpisodeDetail> Episodes { get; } = episodes;

    public string Title { get; } = number switch
    {
        null => "All seasons",
        0 => "Specials",
        _ => $"Season {number}"
    };

    public string Count { get; } = episodes.Count == 1 ? "1 episode" : $"{episodes.Count} episodes";
}

public class ShowDetailDialogViewModel : ViewModelBase
{
    public static readonly string DialogTitle = "Show {0} Details";

    private readonly ILogger<ShowDetailDialogViewModel> _logger;
    private TvShow _show = default!;
    private Bitmap? _banner;
    private IReadOnlyList<SeasonDetail> _seasons = [];
    private SeasonDetail? _selectedSeason;
    private string _summary = string.Empty;

    public ShowDetailDialogViewModel(ILogger<ShowDetailDialogViewModel> logger)
    {
        _logger = logger;
        CloseCommand = ReactiveCommand.Create(() => { App.CloseDialog(this); });
    }

    public ICommand CloseCommand { get; }

    public TvShow Show
    {
        get => _show;
        private set => this.RaiseAndSetIfChanged(ref _show, value);
    }

    public Bitmap? Banner
    {
        get => _banner;
        private set => this.RaiseAndSetIfChanged(ref _banner, value);
    }

    public IReadOnlyList<SeasonDetail> Seasons
    {
        get => _seasons;
        private set => this.RaiseAndSetIfChanged(ref _seasons, value);
    }

    public SeasonDetail? SelectedSeason
    {
        get => _selectedSeason;
        set => this.RaiseAndSetIfChanged(ref _selectedSeason, value);
    }

    /// <summary>
    ///     Gets a one line count of the show's seasons, episodes and files.
    /// </summary>
    public string Summary
    {
        get => _summary;
        private set => this.RaiseAndSetIfChanged(ref _summary, value);
    }

    public void SetShow(TvShow selectedShow)
    {
        Show = selectedShow;
        Banner = LoadBanner(selectedShow);

        var episodes = (selectedShow.Episodes ?? [])
            .OrderBy(x => x.SeasonNumber)
            .ThenBy(x => x.EpisodeNumber)
            .Select(x => new EpisodeDetail(x))
            .ToList();

        var seasons = episodes
            .GroupBy(x => x.Season)
            .Select(x => new SeasonDetail(x.Key, x.ToList()))
            .ToList();

        Seasons = [new SeasonDetail(null, episodes), .. seasons];
        SelectedSeason = Seasons[0];

        Summary = string.Join(", ",
            Plural(seasons.Count, "season"),
            Plural(episodes.Count, "episode"),
            $"{episodes.Count(x => x.FileCount > 0)} with a file",
            $"{episodes.Count(x => x.IsMissing)} missing",
            Plural(episodes.Count(x => x.IsDuplicate), "duplicate"));
    }

    private static string Plural(int count, string noun) => count == 1 ? $"1 {noun}" : $"{count} {noun}s";

    private Bitmap? LoadBanner(TvShow show)
    {
        var imagePath = Path.Combine(AppContext.BaseDirectory, "Images", $"{show.TvdbId}.jpg");
        if (!File.Exists(imagePath))
        {
            return null;
        }

        try
        {
            return new Bitmap(imagePath);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to load image from {ImagePath}", imagePath);
            return null;
        }
    }
}
