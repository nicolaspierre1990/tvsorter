using Avalonia.Controls;

namespace TVSorter.Ui.Views;

public partial class SelectShowView : Window
{
    public SelectShowView()
    {
        InitializeComponent();

        // The view model is set and prepared by the caller, see ShowSorterViewModel.
        Opened += (s, e) => ShowBox.Focus();
    }
}
