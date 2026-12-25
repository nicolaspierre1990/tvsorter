using System;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Threading;
using ReactiveUI;
using TVSorter;
using TVSorter.Ui.Logging;
using TVSorter.Ui.Models;

public class ViewModelBase : ReactiveObject
{
    private const string DefaultBusyTitle = "Loading...";

    // The number of view models that are busy, for ActiveTaskChanged. Only used on the UI thread.
    private static int _busyCount;

    /// <summary>
    ///     Occurs when a view model starts a task, with its name, and when the last one ends, with null.
    /// </summary>
    public static event Action<string?>? ActiveTaskChanged;

    private bool _isBusy;
    private bool _isInitialized;
    private string _busyTitle = DefaultBusyTitle;
    private string _busyDetail = string.Empty;
    private string _progressText = string.Empty;
    private double _progressValue;
    private double _progressMaximum = 1;
    private bool _isProgressIndeterminate = true;

    // The latest report of the library's background threads, applied on the UI thread.
    // Reports are coalesced: a scan logs far more lines than there are frames to show them in.
    private bool _listening;
    private int _updatePosted;
    private volatile string? _pendingDetail;
    private volatile TaskProgressEventArgs? _pendingProgress;

    public bool IsBusy
    {
        get => _isBusy;
        set => this.RaiseAndSetIfChanged(ref _isBusy, value);
    }

    /// <summary>
    ///     Gets the name of the task the view is busy with.
    /// </summary>
    public string BusyTitle
    {
        get => _busyTitle;
        private set => this.RaiseAndSetIfChanged(ref _busyTitle, value);
    }

    /// <summary>
    ///     Gets what the task is doing right now: the item it works on or its latest log message.
    /// </summary>
    public string BusyDetail
    {
        get => _busyDetail;
        private set => this.RaiseAndSetIfChanged(ref _busyDetail, value);
    }

    /// <summary>
    ///     Gets the progress as text, such as "12 of 340", empty while it isn't known.
    /// </summary>
    public string BusyProgressText
    {
        get => _progressText;
        private set => this.RaiseAndSetIfChanged(ref _progressText, value);
    }

    public double BusyProgressValue
    {
        get => _progressValue;
        private set => this.RaiseAndSetIfChanged(ref _progressValue, value);
    }

    public double BusyProgressMaximum
    {
        get => _progressMaximum;
        private set => this.RaiseAndSetIfChanged(ref _progressMaximum, value);
    }

    /// <summary>
    ///     Gets a value indicating whether the task hasn't reported how far it is.
    /// </summary>
    public bool IsBusyProgressIndeterminate
    {
        get => _isProgressIndeterminate;
        private set => this.RaiseAndSetIfChanged(ref _isProgressIndeterminate, value);
    }

    protected ViewModelBase()
    {

    }

    /// <summary>
    ///     Shows or hides the busy overlay. While busy, the overlay follows the progress and the
    ///     log messages that the library reports.
    /// </summary>
    /// <param name="isBusy">Whether the view is busy.</param>
    /// <param name="title">The name of the task, shown on the overlay.</param>
    public void SetIsBusy(bool isBusy, string? title = null)
    {
        if (isBusy)
        {
            BusyTitle = title ?? DefaultBusyTitle;
            BusyDetail = string.Empty;
            ShowProgress(0, 0);
            Listen(true);
        }
        else
        {
            Listen(false);
        }

        var wasBusy = IsBusy;
        IsBusy = isBusy;

        if (isBusy)
        {
            if (!wasBusy)
            {
                _busyCount++;
            }

            ActiveTaskChanged?.Invoke(BusyTitle);
        }
        else if (wasBusy && --_busyCount <= 0)
        {
            _busyCount = 0;
            ActiveTaskChanged?.Invoke(null);
        }
    }

    /// <summary>
    ///     Reports the progress of a task that the view model runs itself. Call it on the UI thread.
    /// </summary>
    protected void ReportProgress(int current, int total, string? item = null)
    {
        ShowProgress(current, total);
        if (item != null)
        {
            BusyDetail = item;
        }
    }

    public async Task EnsureInitialized()
    {
        if (!_isInitialized)
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(2));

            _isInitialized = true;
            await InitializeView(cts.Token);
        }
    }


    public virtual Task InitializeView(CancellationToken cancellationToken)
    {
        return Task.CompletedTask;
    }

    private void Listen(bool listen)
    {
        if (listen == _listening)
        {
            return;
        }

        _listening = listen;
        _pendingDetail = null;
        _pendingProgress = null;

        if (listen)
        {
            LogFeed.Instance.Logged += OnLogged;
            TaskProgress.ProgressChanged += OnProgressChanged;
        }
        else
        {
            LogFeed.Instance.Logged -= OnLogged;
            TaskProgress.ProgressChanged -= OnProgressChanged;
        }
    }

    private void OnLogged(LogEntry entry)
    {
        _pendingDetail = entry.Message;
        PostUpdate();
    }

    private void OnProgressChanged(object? sender, TaskProgressEventArgs e)
    {
        _pendingProgress = e;
        if (!string.IsNullOrEmpty(e.Item))
        {
            _pendingDetail = e.Item;
        }

        PostUpdate();
    }

    private void PostUpdate()
    {
        if (Interlocked.Exchange(ref _updatePosted, 1) == 0)
        {
            Dispatcher.UIThread.Post(ApplyUpdate, DispatcherPriority.Background);
        }
    }

    private void ApplyUpdate()
    {
        Interlocked.Exchange(ref _updatePosted, 0);

        // A report can arrive after the task has ended.
        if (!_listening)
        {
            return;
        }

        var detail = _pendingDetail;
        if (detail != null)
        {
            BusyDetail = detail;
        }

        var progress = _pendingProgress;
        if (progress != null)
        {
            ShowProgress(progress.Current, progress.Total);
        }
    }

    private void ShowProgress(int current, int total)
    {
        if (total > 0)
        {
            BusyProgressMaximum = total;
            BusyProgressValue = Math.Min(current, total);
            BusyProgressText = $"{Math.Min(current, total)} of {total}";
            IsBusyProgressIndeterminate = false;
        }
        else
        {
            IsBusyProgressIndeterminate = true;
            BusyProgressText = string.Empty;
        }
    }
}
