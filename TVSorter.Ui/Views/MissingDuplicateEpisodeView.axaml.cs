using Avalonia.Controls;
using Splat;
using TVSorter.Ui.ViewModels;

namespace TVSorter.Ui.Views;

public partial class MissingDuplicateEpisodeView : UserControl
{
    public MissingDuplicateEpisodeView()
    {
        InitializeComponent();
        var viewModel = Locator.Current.GetService<MissingDuplicateEpisodeViewModel>();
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
