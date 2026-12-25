using ReactiveUI;
using System.Windows.Input;

namespace TVSorter.Ui.ViewModels;

/// <summary>
///     The view model for a dialog asking to confirm an action. Use <see cref="App.ConfirmAsync" /> to show it.
/// </summary>
public class ConfirmDialogViewModel : ViewModelBase
{
    public ConfirmDialogViewModel(string message, string confirmText)
    {
        Message = message;
        ConfirmText = confirmText;
        ConfirmCommand = ReactiveCommand.Create(() =>
        {
            Confirmed = true;
            App.CloseDialog(this, true);
        });
        CancelCommand = ReactiveCommand.Create(() => { App.CloseDialog(this, false); });
    }

    public string Message { get; }

    public string ConfirmText { get; }

    public ICommand ConfirmCommand { get; }

    public ICommand CancelCommand { get; }

    /// <summary>
    ///     Gets a value indicating whether the action was confirmed rather than the dialog dismissed.
    /// </summary>
    public bool Confirmed { get; private set; }
}
