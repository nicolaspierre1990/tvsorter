using Avalonia.Controls;

namespace TVSorter.Ui.Views;

public partial class AboutDialogView : Window
{
    public AboutDialogView()
    {
        InitializeComponent();
        Opened += (s, e) => CloseButton.Focus();
    }
}
