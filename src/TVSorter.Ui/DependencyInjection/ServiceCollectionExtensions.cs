using Microsoft.Extensions.DependencyInjection;
using TVSorter.Ui.Services;
using TVSorter.Ui.ViewModels;

namespace TVSorter.Ui.DependencyInjection;

public static class ServiceCollectionExtensions
{
    /// <summary>
    ///     Adds the view models that live as long as the application. The views resolve theirs from
    ///     <see cref="App" />. Dialog view models that are created per use are not registered.
    /// </summary>
    public static IServiceCollection AddViewModels(this IServiceCollection services)
    {
        services.AddSingleton<SplashScreenViewModel>();
        services.AddSingleton<MainWindowViewModel>();
        services.AddSingleton<ShowSorterViewModel>();
        services.AddSingleton<ShowsViewModel>();
        services.AddSingleton<MissingDuplicateEpisodeViewModel>();
        services.AddSingleton<LogViewModel>();
        services.AddSingleton<SettingsViewModel>();
        services.AddSingleton<AddShowsDialogViewModel>();
        services.AddSingleton<SelectShowViewModel>();
        services.AddSingleton<ShowDetailDialogViewModel>();

        return services;
    }

    /// <summary>
    ///     Adds the services of the application itself.
    /// </summary>
    public static IServiceCollection AddAppServices(this IServiceCollection services)
    {
        services.AddSingleton<UpdateService>();
        services.AddSingleton<PosterService>();

        return services;
    }
}
