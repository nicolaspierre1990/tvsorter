using Avalonia.Threading;
using ReactiveUI;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Input;
using TVSorter.Ui.Logging;
using TVSorter.Ui.Models;

namespace TVSorter.Ui.ViewModels;

public class LogViewModel : ViewModelBase
{
    /// <summary>
    ///     The number of messages kept, the oldest are dropped beyond this.
    /// </summary>
    private const int MaxEntries = LogFeed.MaxHistory;

    private readonly List<LogEntry> _allEntries = [];
    private ObservableCollection<LogEntry> _entries = [];
    private bool _showInfo = true;
    private bool _showWarnings = true;
    private bool _showErrors = true;
    private bool _autoScroll = true;
    private string _summary = string.Empty;

    public LogViewModel()
    {
        ClearCommand = ReactiveCommand.Create(Clear);

        // The feed keeps what was logged before this point, so nothing is lost.
        _allEntries.AddRange(LogFeed.Instance.SubscribeWithHistory(OnLogged));
        ApplyFilter();
    }

    /// <summary>
    ///     Occurs when a message is appended to <see cref="Entries" />, not when the list is rebuilt.
    /// </summary>
    public event Action<LogEntry>? EntryAppended;

    public ICommand ClearCommand { get; }

    /// <summary>
    ///     Gets the messages that pass the level filters.
    /// </summary>
    public ObservableCollection<LogEntry> Entries
    {
        get => _entries;
        private set => this.RaiseAndSetIfChanged(ref _entries, value);
    }

    public bool ShowInfo
    {
        get => _showInfo;
        set
        {
            this.RaiseAndSetIfChanged(ref _showInfo, value);
            ApplyFilter();
        }
    }

    public bool ShowWarnings
    {
        get => _showWarnings;
        set
        {
            this.RaiseAndSetIfChanged(ref _showWarnings, value);
            ApplyFilter();
        }
    }

    public bool ShowErrors
    {
        get => _showErrors;
        set
        {
            this.RaiseAndSetIfChanged(ref _showErrors, value);
            ApplyFilter();
        }
    }

    public bool AutoScroll
    {
        get => _autoScroll;
        set => this.RaiseAndSetIfChanged(ref _autoScroll, value);
    }

    public string Summary
    {
        get => _summary;
        private set => this.RaiseAndSetIfChanged(ref _summary, value);
    }

    private void OnLogged(LogEntry entry)
    {
        // Messages are logged from background threads too, the collection is bound to the UI.
        if (Dispatcher.UIThread.CheckAccess())
        {
            Append(entry);
        }
        else
        {
            Dispatcher.UIThread.Post(() => Append(entry));
        }
    }

    private void Append(LogEntry entry)
    {
        _allEntries.Add(entry);
        if (_allEntries.Count > MaxEntries)
        {
            var oldest = _allEntries[0];
            _allEntries.RemoveAt(0);
            if (Entries.Count > 0 && ReferenceEquals(Entries[0], oldest))
            {
                Entries.RemoveAt(0);
            }
        }

        if (IsVisible(entry))
        {
            Entries.Add(entry);
            EntryAppended?.Invoke(entry);
        }

        UpdateSummary();
    }

    private bool IsVisible(LogEntry entry) => entry.Type switch
    {
        LogType.Error => ShowErrors,
        LogType.Warning => ShowWarnings,
        _ => ShowInfo
    };

    private void ApplyFilter()
    {
        Entries = new ObservableCollection<LogEntry>(_allEntries.Where(IsVisible));
        UpdateSummary();
    }

    private void Clear()
    {
        _allEntries.Clear();
        Entries.Clear();
        UpdateSummary();
    }

    private void UpdateSummary()
    {
        var warnings = _allEntries.Count(x => x.IsWarning);
        var errors = _allEntries.Count(x => x.IsError);
        var shown = Entries.Count == _allEntries.Count ? string.Empty : $" ({Entries.Count} shown)";
        Summary = $"{Plural(_allEntries.Count, "message")}{shown}, {Plural(warnings, "warning")}, {Plural(errors, "error")}";
    }

    private static string Plural(int count, string noun) => count == 1 ? $"1 {noun}" : $"{count} {noun}s";
}
