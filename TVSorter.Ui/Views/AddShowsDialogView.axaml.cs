using Avalonia.Controls;
using TVSorter.Ui.ViewModels;

namespace TVSorter.Ui.Views;

public partial class AddShowsDialogView : Window
{
    public AddShowsDialogView()
    {
        InitializeComponent();
        var viewModel = App.GetService<AddShowsDialogViewModel>();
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