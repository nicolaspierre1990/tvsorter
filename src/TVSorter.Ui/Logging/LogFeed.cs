using Serilog.Core;
using Serilog.Events;
using System;
using System.Collections.Generic;
using TVSorter.Ui.Models;

namespace TVSorter.Ui.Logging;

/// <summary>
///     A Serilog sink that hands the log events to the user interface: the log view, the status bar
///     and the busy overlay. It keeps the most recent messages, so a subscriber can also get what
///     was logged before it subscribed.
/// </summary>
public sealed class LogFeed : ILogEventSink
{
    /// <summary>
    ///     The number of messages kept for late subscribers, the oldest are dropped beyond this.
    /// </summary>
    public const int MaxHistory = 5000;

    private readonly object _gate = new();
    private readonly Queue<LogEntry> _history = new();
    private Action<LogEntry>? _logged;

    private LogFeed()
    {
    }

    /// <summary>
    ///     Gets the feed of the application. It is registered as a sink of the application's logger.
    /// </summary>
    public static LogFeed Instance { get; } = new();

    /// <summary>
    ///     Occurs when a message is logged. It is raised on the thread that logged the message.
    /// </summary>
    public event Action<LogEntry> Logged
    {
        add
        {
            lock (_gate)
            {
                _logged += value;
            }
        }
        remove
        {
            lock (_gate)
            {
                _logged -= value;
            }
        }
    }

    /// <summary>
    ///     Subscribes to the feed and returns the messages logged so far, oldest first.
    ///     No message is both returned and passed to the handler.
    /// </summary>
    public IReadOnlyList<LogEntry> SubscribeWithHistory(Action<LogEntry> handler)
    {
        lock (_gate)
        {
            _logged += handler;
            return _history.ToArray();
        }
    }

    public void Emit(LogEvent logEvent)
    {
        var entry = new LogEntry(logEvent);
        Action<LogEntry>? logged;

        lock (_gate)
        {
            _history.Enqueue(entry);
            if (_history.Count > MaxHistory)
            {
                _history.Dequeue();
            }

            logged = _logged;
        }

        logged?.Invoke(entry);
    }
}
