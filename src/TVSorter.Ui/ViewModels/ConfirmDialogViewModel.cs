using ReactiveUI;
using System.Windows.Input;

namespace TVSorter.Ui.ViewModels;

/// <summary>
///     The view model for a dialog asking to confirm an action, or showing a message.
///     Use <see cref="App.ConfirmAsync" /> or <see cref="App.ShowMessageAsync" /> to show it.
/// </summary>
public class ConfirmDialogViewModel : ViewModelBase
{
    public ConfirmDialogViewModel(string message, string confirmText, bool showCancel = true)
    {
        Message = message;
        ConfirmText = confirmText;
        ShowCancel = showCancel;
        ConfirmCommand = ReactiveCommand.Create(() =>
        {
            Confirmed = true;
            App.CloseDialog(this, true);
        });
        CancelCommand = ReactiveCommand.Create(() => { App.CloseDialog(this, false); });
    }

    public string Message { get; }

    public string ConfirmText { get; }

    /// <summary>
    ///     Gets a value indicating whether the dialog has a Cancel button. Without one it is a
    ///     message with a single button to close it.
    /// </summary>
    public bool ShowCancel { get; }

    public ICommand ConfirmCommand { get; }

    public ICommand CancelCommand { get; }

    /// <summary>
    ///     Gets a value indicating whether the action was confirmed rather than the dialog dismissed.
    /// </summary>
    public bool Confirmed { get; private set; }
}
