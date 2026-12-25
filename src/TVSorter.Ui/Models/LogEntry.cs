using Serilog.Events;
using Serilog.Formatting.Display;
using System;
using System.IO;

namespace TVSorter.Ui.Models;

/// <summary>
///     The kind of a log message, as the log view groups them.
/// </summary>
public enum LogType
{
    Info,
    Warning,
    Error,
}

/// <summary>
///     A log message as displayed in the log view.
/// </summary>
public class LogEntry
{
    private static readonly MessageTemplateTextFormatter MessageFormatter = new("{Message:lj}");

    public LogEntry(LogEvent logEvent)
    {
        Time = logEvent.Timestamp.LocalDateTime;
        Type = logEvent.Level switch
        {
            >= LogEventLevel.Error => LogType.Error,
            LogEventLevel.Warning => LogType.Warning,
            _ => LogType.Info
        };

        // The stack trace of an exception is in the log file, the view only shows what went wrong.
        var message = Render(logEvent);
        Message = logEvent.Exception == null || message.Contains(logEvent.Exception.Message)
            ? message
            : $"{message.TrimEnd('.', ' ')}: {logEvent.Exception.Message}";
    }

    /// <summary>
    ///     Renders the message the way the log file has it: strings without quotes around them.
    /// </summary>
    private static string Render(LogEvent logEvent)
    {
        using var writer = new StringWriter();
        MessageFormatter.Format(logEvent, writer);
        return writer.ToString();
    }

    public DateTime Time { get; }

    public LogType Type { get; }

    public string Message { get; }

    public bool IsWarning => Type == LogType.Warning;

    public bool IsError => Type == LogType.Error;

    public override string ToString() => $"{Time:yyyy-MM-dd HH:mm:ss} [{Type}] {Message}";
}
