using ReactiveUI;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using TVSorter.Model;

namespace TVSorter.Ui.ViewModels;

/// <summary>
///     An episode as displayed in the set episode dialog.
/// </summary>
public record EpisodeChoice(Episode Episode)
{
    public string Display => string.IsNullOrWhiteSpace(Episode.Name)
        ? $"{Episode.EpisodeNumber:00}"
        : $"{Episode.EpisodeNumber:00} - {Episode.Name}";
}

/// <summary>
///     The view model for the dialog that picks an episode of a show.
///     Created per use, it is not registered in the DI container.
/// </summary>
public class SetEpisodeViewModel : ViewModelBase
{
    private readonly List<Episode> _allEpisodes;
    private int? _selectedSeason;
    private List<EpisodeChoice> _episodes = [];
    private EpisodeChoice? _selectedEpisode;

    public SetEpisodeViewModel(TvShow show, Episode? current)
    {
        ShowName = show.Name;
        _allEpisodes = (show.Episodes ?? [])
            .OrderBy(x => x.SeasonNumber)
            .ThenBy(x => x.EpisodeNumber)
            .ToList();
        Seasons = _allEpisodes.Select(x => x.SeasonNumber).Distinct().ToList();

        ConfirmCommand = ReactiveCommand.Create(
            Confirm,
            this.WhenAnyValue(x => x.SelectedEpisode, (EpisodeChoice? x) => x != null));

        if (Seasons.Count > 0)
        {
            SelectedSeason = current != null && Seasons.Contains(current.SeasonNumber)
                ? current.SeasonNumber
                : Seasons.FirstOrDefault(x => x > 0, Seasons[0]);

            if (current != null)
            {
                SelectedEpisode = Episodes.FirstOrDefault(x => x.Episode.EpisodeNumber == current.EpisodeNumber)
                    ?? SelectedEpisode;
            }
        }
    }

    public ICommand ConfirmCommand { get; }

    public string ShowName { get; }

    public List<int> Seasons { get; }

    /// <summary>
    ///     Gets a value indicating whether the dialog was confirmed rather than dismissed.
    /// </summary>
    public bool Confirmed { get; private set; }

    public int? SelectedSeason
    {
        get => _selectedSeason;
        set
        {
            if (_selectedSeason == value)
            {
                return;
            }

            this.RaiseAndSetIfChanged(ref _selectedSeason, value);
            Episodes = _allEpisodes
                .Where(x => x.SeasonNumber == value)
                .Select(x => new EpisodeChoice(x))
                .ToList();
            SelectedEpisode = Episodes.FirstOrDefault();
        }
    }

    public List<EpisodeChoice> Episodes
    {
        get => _episodes;
        private set => this.RaiseAndSetIfChanged(ref _episodes, value);
    }

    public EpisodeChoice? SelectedEpisode
    {
        get => _selectedEpisode;
        set => this.RaiseAndSetIfChanged(ref _selectedEpisode, value);
    }

    private void Confirm()
    {
        Confirmed = true;
        App.CloseDialog(this, true);
    }
}
