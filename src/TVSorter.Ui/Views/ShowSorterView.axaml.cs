using Avalonia.Controls;
using TVSorter.Ui.ViewModels;

namespace TVSorter.Ui.Views;

public partial class ShowSorterView : UserControl
{
    public ShowSorterView()
    {
        InitializeComponent();
        var viewModel = App.GetService<ShowSorterViewModel>();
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