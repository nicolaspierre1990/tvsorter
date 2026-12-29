using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.Markup.Xaml;
using TVSorter.Ui.ViewModels;

namespace TVSorter.Ui.Views;

public partial class ShowsView : UserControl
{
    /// <summary>
    ///     Shows the time of the last update, or that there was none.
    /// </summary>
    public static readonly IValueConverter LastUpdatedText = new FuncValueConverter<DateTime, string>(
        x => x == DateTime.MinValue ? "Never" : x.ToString("yyyy-MM-dd HH:mm:ss"));

    public ShowsView()
    {
        InitializeComponent();
        var viewModel = App.GetService<ShowsViewModel>();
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