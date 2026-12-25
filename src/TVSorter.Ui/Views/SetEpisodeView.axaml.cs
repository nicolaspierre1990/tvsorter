using Avalonia.Controls;
using Avalonia.Interactivity;

namespace TVSorter.Ui.Views;

public partial class SetEpisodeView : Window
{
    public SetEpisodeView()
    {
        InitializeComponent();
    }

    private void CancelButton_Click(object? sender, RoutedEventArgs e) => Close();
}
