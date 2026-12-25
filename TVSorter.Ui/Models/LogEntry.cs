using System;

namespace TVSorter.Ui.Models;

/// <summary>
///     A log message as displayed in the log view.
/// </summary>
public class LogEntry(LogMessageEventArgs args)
{
    public DateTime Time { get; } = args.LogTime;

    public LogType Type { get; } = args.Type;

    public string Message { get; } = args.LogMessage;

    public bool IsWarning => Type == LogType.Warning;

    public bool IsError => Type == LogType.Error;

    public override string ToString() => $"{Time:yyyy-MM-dd HH:mm:ss} [{Type}] {Message}";
}
