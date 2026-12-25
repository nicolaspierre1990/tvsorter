using Avalonia;
using Avalonia.Controls;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ReactiveUI.Avalonia;
using Serilog;
using Serilog.Events;
using System;
using System.IO;
using System.Reflection;
using TheTvdbDotNet;
using TVSorter.Ui.DependencyInjection;
using TVSorter.Ui.Logging;
using Velopack;

namespace TVSorter.Ui;

internal class Program
{
    private static readonly string LogFolder = AppPaths.LogsDirectory;

    private const string LogFileTemplate =
        "{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level:u3}] {SourceContext}: {Message:lj}{NewLine}{Exception}";

    // Initialization code. Don't use any Avalonia, third-party APIs or any
    // SynchronizationContext-reliant code before AppMain is called: things aren't initialized
    // yet and stuff might break.
    [STAThread]
    public static void Main(string[] args)
    {
        // First, before anything else: the installer and the updater start the application with
        // arguments to finish their work, this handles those and exits.
        VelopackApp.Build().Run();

        // Everything the application and the library log goes through this logger: to the log file,
        // and from Information up to the user interface.
        var logger = new LoggerConfiguration()
            .MinimumLevel.Debug()
            .WriteTo.File(
                Path.Combine(LogFolder, "application-log-.txt"),
                rollingInterval: RollingInterval.Day,
                outputTemplate: LogFileTemplate)
            .WriteTo.Sink(LogFeed.Instance, LogEventLevel.Information)
            .Enrich.FromLogContext()
            .Enrich.WithMachineName()
            .Enrich.WithThreadId()
            .CreateLogger();

        try
        {
            logger.Information("Starting TVSorter application {Version}", Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "0.0.0.0");

            using var services = BuildServices(logger);
            App.Services = services;

            BuildAvaloniaApp()
                .StartWithClassicDesktopLifetime(args, ShutdownMode.OnMainWindowClose);
        }
        catch (Exception ex)
        {
            logger.Fatal(ex, "Application terminated unexpectedly: {Error}", ex.Message);
        }
        finally
        {
            logger.Dispose();
        }
    }

    /// <summary>
    ///     Builds the application's services: configuration, logging, the TheTVDB client, the library
    ///     and the view models.
    /// </summary>
    private static ServiceProvider BuildServices(Serilog.ILogger logger)
    {
        IConfiguration configuration = new ConfigurationBuilder()
            // The settings file ships with the application, wherever it is started from.
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: false, reloadOnChange: true)
            // The TheTVDB API key of a developer's machine. It is not in the repository.
            .AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: true)
            .AddEnvironmentVariables("DOTNET_")
            .Build();

        var apiKey = configuration.GetSection("tvdb").GetValue<string>("apiKey") ?? string.Empty;
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            logger.Warning("No TheTVDB API key is configured (tvdb:apiKey). Searching and updating shows will fail.");
        }

        var services = new ServiceCollection();
        services.AddSingleton(configuration);
        // The services take an ILogger<T>, Serilog writes what they log.
        services.AddLogging(builder => builder.AddSerilog(logger).SetMinimumLevel(LogLevel.Debug));
        services.AddTheTvdbDotNet(apiKey);
        services.AddTvSorterLib();
        services.AddViewModels();
        services.AddAppServices();

        // Validated now, so a service that can't be created fails at startup rather than on first use.
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true });
    }

    // Avalonia configuration, don't remove; also used by visual designer.
    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace()
            .UseReactiveUI(_ => { });
}
