using Serilog;
using Serilog.Core;
using Serilog.Events;
using Serilog.Formatting.Display;
using Spectre.Console;

namespace TVSorter.Cmd.Infrastructure;

/// <summary>
///     Shows what the library reports on the console: its log messages as lines and the progress
///     of its long running tasks as a progress bar.
/// </summary>
internal static class ConsoleReporter
{
    // Warnings and errors only, unless the command is run with --verbose.
    private static readonly LoggingLevelSwitch LevelSwitch = new(LogEventLevel.Warning);

    private const int MaxItemLength = 40;

    /// <summary>
    ///     Gets the number of errors the library has logged.
    /// </summary>
    public static int ErrorCount { get; private set; }

    /// <summary>
    ///     Creates the logger of the application, it writes to the console.
    /// </summary>
    public static Logger CreateLogger()
        => new LoggerConfiguration()
            .MinimumLevel.ControlledBy(LevelSwitch)
            .WriteTo.Sink(new ConsoleSink())
            .CreateLogger();

    /// <summary>
    ///     Sets whether to write all the log messages, not only the warnings and the errors.
    /// </summary>
    public static void SetVerbose(bool verbose)
        => LevelSwitch.MinimumLevel = verbose ? LogEventLevel.Information : LogEventLevel.Warning;

    /// <summary>
    ///     Runs a task of the library behind a progress bar. The bar shows a count where the task
    ///     reports one, and is indeterminate otherwise.
    /// </summary>
    /// <param name="title">The name of the task.</param>
    /// <param name="action">The task.</param>
    public static Task RunWithProgressAsync(string title, Func<Task> action)
    {
        return AnsiConsole.Progress()
            .AutoClear(true)
            .Columns(
                new SpinnerColumn(),
                new TaskDescriptionColumn { Alignment = Justify.Left },
                new ProgressBarColumn(),
                new PercentageColumn())
            .StartAsync(async context =>
            {
                var task = context.AddTask(Markup.Escape(title));
                task.IsIndeterminate = true;

                void OnProgressChanged(object? sender, TaskProgressEventArgs e)
                {
                    if (!e.IsDeterminate)
                    {
                        task.IsIndeterminate = true;
                        task.Description = Markup.Escape(e.Item ?? title);
                        return;
                    }

                    task.IsIndeterminate = false;
                    task.MaxValue = e.Total;
                    task.Value = e.Current;
                    task.Description = string.IsNullOrEmpty(e.Item)
                        ? Markup.Escape(title)
                        : $"{Markup.Escape(title)} [grey]{Markup.Escape(Shorten(e.Item))}[/]";
                }

                TaskProgress.ProgressChanged += OnProgressChanged;
                try
                {
                    await action();
                }
                finally
                {
                    TaskProgress.ProgressChanged -= OnProgressChanged;
                }
            });
    }

    /// <summary>
    ///     Writes the log events as coloured lines. Spectre.Console keeps them above a running progress bar.
    /// </summary>
    private sealed class ConsoleSink : ILogEventSink
    {
        private static readonly MessageTemplateTextFormatter MessageFormatter = new("{Message:lj}");

        public void Emit(LogEvent logEvent)
        {
            var colour = logEvent.Level switch
            {
                >= LogEventLevel.Error => "red",
                LogEventLevel.Warning => "yellow",
                _ => "default"
            };

            if (logEvent.Level >= LogEventLevel.Error)
            {
                ErrorCount++;
            }

            // Rendered as literals, so strings don't get quotes around them.
            using var writer = new StringWriter();
            MessageFormatter.Format(logEvent, writer);
            var message = writer.ToString();
            if (logEvent.Exception != null)
            {
                message = $"{message.TrimEnd('.', ' ')}: {logEvent.Exception.Message}";
            }

            AnsiConsole.MarkupLine($"[grey]{logEvent.Timestamp:HH:mm:ss}[/] [{colour}]{Markup.Escape(message)}[/]");
        }
    }

    private static string Shorten(string text)
        => text.Length <= MaxItemLength ? text : string.Concat(text.AsSpan(0, MaxItemLength - 3), "...");
}
