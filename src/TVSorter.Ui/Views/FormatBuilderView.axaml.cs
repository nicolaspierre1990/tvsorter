using Avalonia.Controls;

namespace TVSorter.Ui.Views;

public partial class FormatBuilderView : Window
{
    public FormatBuilderView()
    {
        InitializeComponent();
        Opened += (s, e) => FormatBox.Focus();
    }
}
