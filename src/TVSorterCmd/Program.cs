// --------------------------------------------------------------------------------------------------------------------
// <copyright company="TVSorter" file="Program.cs">
//   2025 - Andrew Jackson & Nicolas Pierre
// </copyright>
// <summary>
//   TVSorterCmd's program.
// </summary>
// --------------------------------------------------------------------------------------------------------------------

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Serilog;
using Spectre.Console;
using Spectre.Console.Cli;
using System.Reflection;
using TheTvdbDotNet;
using TVSorter.Cmd.Commands;
using TVSorter.Cmd.Infrastructure;

namespace TVSorter.Cmd;

/// <summary>
///     Entry point class for the TVSorter Command Line application.
/// </summary>
internal static class Program
{
    /// <summary>
    ///     The program's entry point.
    /// </summary>
    /// <param name="args">
    ///     The command line arguments.
    /// </param>
    /// <returns>
    ///     0 if the command succeeded.
    /// </returns>
    public static async Task<int> Main(string[] args)
    {
        // For the borders of the tables and the progress bar.
        Console.OutputEncoding = System.Text.Encoding.UTF8;

        // Only one instance at a time: two of them sorting the same files would get in each other's way.
        using var mutex = new Mutex(true, "TVSorterCmd", out var isOnlyInstance);
        if (!isOnlyInstance)
        {
            AnsiConsole.MarkupLine("[red]TVSorterCmd is already running.[/]");
            return 1;
        }

        using var logger = ConsoleReporter.CreateLogger();
        var app = new CommandApp(new TypeRegistrar(BuildServices(logger)));
        app.Configure(config =>
        {
            config.SetApplicationName("TVSorterCmd");
            config.SetApplicationVersion(GetVersion());

            config.SetInterceptor(new LogInterceptor());

            config.AddCommand<ScanCommand>("scan")
                .WithExample("scan")
                .WithExample("scan", "--subdirectory", "Downloads");
            config.AddCommand<MoveCommand>("move")
                .WithExample("move");
            config.AddCommand<CopyCommand>("copy")
                .WithExample("copy");
            config.AddCommand<UpdateCommand>("update")
                .WithExample("update")
                .WithExample("update", "\"Show Name\"");

            config.SetExceptionHandler((exception, _) =>
            {
                // A mistake on the command line comes with an explanation of its own.
                if (exception is CommandAppException { Pretty: { } explanation })
                {
                    AnsiConsole.Write(explanation);
                }
                else
                {
                    AnsiConsole.MarkupLine($"[red]Error: {Markup.Escape(exception.Message)}[/]");
                }

                return 1;
            });
        });

        var exitCode = await app.RunAsync(args);

        // A command that finished can still have failed on some files or shows, the library logs those.
        return exitCode == 0 && ConsoleReporter.ErrorCount > 0 ? 1 : exitCode;
    }

    /// <summary>
    ///     Registers the TheTVDB client and the library. The commands are added by Spectre.Console.Cli.
    /// </summary>
    private static ServiceCollection BuildServices(Serilog.ILogger logger)
    {
        // The settings file is next to the executable, wherever the command is run from.
        var configuration = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: true)
            // The TheTVDB API key of a developer's machine. It is not in the repository.
            .AddJsonFile("appsettings.Local.json", optional: true)
            .AddEnvironmentVariables("DOTNET_")
            .Build();

        var apiKey = configuration.GetSection("tvdb").GetValue<string>("apiKey") ?? string.Empty;
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            logger.Warning("No TheTVDB API key is configured (tvdb:apiKey). Searching and updating shows will fail.");
        }

        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        // The services take an ILogger<T>, Serilog writes what they log to the console.
        services.AddLogging(builder => builder.AddSerilog(logger));
        services.AddTheTvdbDotNet(apiKey);
        services.AddTvSorterLib();
        return services;
    }

    private static string GetVersion()
    {
        var version = Assembly.GetExecutingAssembly()
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0";

        // Without the commit hash that the build appends.
        return version.Split('+')[0];
    }

    /// <summary>
    ///     Applies the --verbose option before the command runs.
    /// </summary>
    private sealed class LogInterceptor : ICommandInterceptor
    {
        public void Intercept(CommandContext context, CommandSettings settings)
            => ConsoleReporter.SetVerbose(settings is LogSettings { Verbose: true });
    }
}
