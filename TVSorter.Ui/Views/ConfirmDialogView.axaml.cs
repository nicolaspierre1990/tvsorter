using Avalonia.Controls;

namespace TVSorter.Ui.Views;

public partial class ConfirmDialogView : Window
{
    public ConfirmDialogView()
    {
        InitializeComponent();
        Opened += (s, e) => CancelButton.Focus();
    }
}
