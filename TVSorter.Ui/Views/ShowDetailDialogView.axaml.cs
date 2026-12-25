using Avalonia.Controls;

namespace TVSorter.Ui.Views;

public partial class ShowDetailDialogView : Window
{
    public ShowDetailDialogView()
    {
        // The view model is set by App.ShowDialog, after ShowsViewModel gave it the show.
        InitializeComponent();
    }
}
