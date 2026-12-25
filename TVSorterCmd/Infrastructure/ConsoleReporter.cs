using Spectre.Console;

namespace TVSorter.Cmd.Infrastructure;

/// <summary>
///     Shows what the library reports on the console: its log messages as lines and the progress
///     of its long running tasks as a progress bar.
/// </summary>
internal static class ConsoleReporter
{
    private const int MaxItemLength = 40;

    /// <summary>
    ///     Gets the number of errors the library has logged.
    /// </summary>
    public static int ErrorCount { get; private set; }

    private static bool _verbose;

    /// <summary>
    ///     Starts writing the library's log messages to the console. The library caches its messages
    ///     until there is a subscriber, so this also writes what was logged before.
    /// </summary>
    /// <param name="verbose">Whether to write all the messages, not only the warnings and the errors.</param>
    public static void WriteLogToConsole(bool verbose)
    {
        _verbose = verbose;
        Logger.LogMessage += OnLogMessage;
        Logger.ReadCachedMessages();
    }

    /// <summary>
    ///     Runs a task of the library behind a progress bar. The bar shows a count where the task
    ///     reports one, and is indeterminate otherwise.
    /// </summary>
    /// <param name="title">The name of the task.</param>
    /// <param name="action">The task. It runs on the calling thread.</param>
    public static void RunWithProgress(string title, Action action)
    {
        AnsiConsole.Progress()
            .AutoClear(true)
            .Columns(
                new SpinnerColumn(),
                new TaskDescriptionColumn { Alignment = Justify.Left },
                new ProgressBarColumn(),
                new PercentageColumn())
            .Start(context =>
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
                    action();
                }
                finally
                {
                    TaskProgress.ProgressChanged -= OnProgressChanged;
                }
            });
    }

    private static void OnLogMessage(object? sender, LogMessageEventArgs e)
    {
        var colour = e.Type switch
        {
            LogType.Error => "red",
            LogType.Warning => "yellow",
            _ => "default"
        };

        if (e.Type == LogType.Error)
        {
            ErrorCount++;
        }
        else if (e.Type != LogType.Warning && !_verbose)
        {
            return;
        }

        AnsiConsole.MarkupLine($"[grey]{e.LogTime:HH:mm:ss}[/] [{colour}]{Markup.Escape(e.LogMessage)}[/]");
    }

    private static string Shorten(string text)
        => text.Length <= MaxItemLength ? text : string.Concat(text.AsSpan(0, MaxItemLength - 3), "...");
}
