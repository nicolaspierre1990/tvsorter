using Avalonia.Controls;
using Avalonia.Threading;
using Splat;
using TVSorter.Ui.Models;
using TVSorter.Ui.ViewModels;

namespace TVSorter.Ui.Views;

public partial class LogView : UserControl
{
    private readonly LogViewModel? _viewModel;

    public LogView()
    {
        InitializeComponent();
        _viewModel = Locator.Current.GetService<LogViewModel>();
        DataContext = _viewModel;

        AttachedToVisualTree += async (s, e) =>
        {
            if (_viewModel != null)
            {
                // The view model outlives this view, so the handler is removed again on detach.
                _viewModel.EntryAppended += OnEntryAppended;
                await _viewModel.EnsureInitialized();
                ScrollToEnd();
            }
        };

        DetachedFromVisualTree += (s, e) =>
        {
            if (_viewModel != null)
            {
                _viewModel.EntryAppended -= OnEntryAppended;
            }
        };
    }

    private void OnEntryAppended(LogEntry entry) => ScrollToEnd();

    private void ScrollToEnd()
    {
        if (_viewModel is not { AutoScroll: true } || _viewModel.Entries.Count == 0)
        {
            return;
        }

        // Posted so the list has laid out the new item before it is scrolled to.
        Dispatcher.UIThread.Post(() =>
        {
            var count = _viewModel.Entries.Count;
            if (count > 0)
            {
                LogList.ScrollIntoView(count - 1);
            }
        }, DispatcherPriority.Background);
    }
}
