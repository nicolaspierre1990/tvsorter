using Avalonia.Controls;
using TVSorter.Ui.ViewModels;

namespace TVSorter.Ui.Views;

public partial class ConfirmDialogView : Window
{
    public ConfirmDialogView()
    {
        InitializeComponent();
        Opened += (s, e) =>
        {
            if (DataContext is ConfirmDialogViewModel { ShowCancel: false })
            {
                ConfirmButton.Focus();
            }
            else
            {
                CancelButton.Focus();
            }
        };
    }
}
