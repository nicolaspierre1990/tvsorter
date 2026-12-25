using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using TVSorter.Ui.ViewModels;

namespace TVSorter.Ui.Views;

public partial class SettingsView : UserControl
{
    public SettingsView()
    {
        InitializeComponent();
        var viewModel = App.GetService<SettingsViewModel>();
        DataContext = viewModel;

        AttachedToVisualTree += async (s, e) =>
        {
            if (viewModel != null)
            {
                await viewModel.EnsureInitialized();
            }
        };
    }
}