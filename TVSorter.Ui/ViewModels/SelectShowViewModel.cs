using Microsoft.Extensions.Logging;
using ReactiveUI;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using TVSorter.Model;
using TVSorter.Repostitory;

namespace TVSorter.Ui.ViewModels;

public class SelectShowViewModel : ViewModelBase
{
    private readonly ITvShowRepository _tvShowRepository;
    private ObservableCollection<TvShow> _shows = [];
    private TvShow? _selectedShow;

    public SelectShowViewModel(ILogger<SelectShowViewModel> logger, ITvShowRepository tvShowRepository)
    {
        _tvShowRepository = tvShowRepository;
        ConfirmCommand = ReactiveCommand.Create(
            Confirm,
            this.WhenAnyValue(x => x.SelectedShow, (TvShow? show) => show != null));
        CancelCommand = ReactiveCommand.Create(() => { App.CloseDialog(this, false); });
    }

    public ICommand ConfirmCommand { get; }

    public ICommand CancelCommand { get; }

    public ObservableCollection<TvShow> Shows
    {
        get => _shows;
        private set => this.RaiseAndSetIfChanged(ref _shows, value);
    }

    public TvShow? SelectedShow
    {
        get => _selectedShow;
        set => this.RaiseAndSetIfChanged(ref _selectedShow, value);
    }

    /// <summary>
    ///     Gets a value indicating whether the dialog was confirmed rather than dismissed.
    /// </summary>
    public bool Confirmed { get; private set; }

    /// <summary>
    ///     Clears the previous choice and reloads the shows. This view model is a singleton,
    ///     so it is called before every use of the dialog.
    /// </summary>
    public async Task PrepareAsync(CancellationToken cancellationToken = default)
    {
        Reset();
        var shows = await _tvShowRepository.GetTvShowsAsync(cancellationToken);
        Shows = new ObservableCollection<TvShow>(shows.OrderBy(x => x.Name));
    }

    /// <summary>
    ///     Forgets the selected show, so it can't be applied by a later use of the dialog.
    /// </summary>
    public void Reset()
    {
        Confirmed = false;
        SelectedShow = null;
    }

    private void Confirm()
    {
        Confirmed = true;
        App.CloseDialog(this, true);
    }
}
