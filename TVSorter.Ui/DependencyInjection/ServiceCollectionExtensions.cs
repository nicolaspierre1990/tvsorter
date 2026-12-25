using Microsoft.Extensions.DependencyInjection;
using Serilog;
using TVSorter.Ui.ViewModels;

namespace TVSorter.Ui.DependencyInjection;

public static class ServiceCollectionExtensions
{
    /// <summary>
    ///     Adds logging to the application's Serilog logger, so services can take an ILogger of their type.
    /// </summary>
    public static IServiceCollection AddAppLogging(this IServiceCollection services, ILogger logger)
        => services.AddLogging(builder => builder.AddSerilog(logger));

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
}
