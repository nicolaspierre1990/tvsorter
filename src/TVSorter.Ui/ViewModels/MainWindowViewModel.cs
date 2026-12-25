using Avalonia.Threading;
using ReactiveUI;
using ReactiveUI.Primitives;
using System;
using TVSorter.Ui.Logging;
using TVSorter.Ui.Models;
using TVSorter.Ui.Services;
using System.Threading.Tasks;

namespace TVSorter.Ui.ViewModels;

public class MainWindowViewModel : ViewModelBase
{
    private const string ReadyStatus = "Ready";

    private string _title = default!;
    private string _statusText = ReadyStatus;
    private string _lastMessage = string.Empty;
    private bool _lastMessageIsWarning;
    private bool _lastMessageIsError;
    public ReactiveCommand<RxVoid, RxVoid> ExitCommand { get; set; }
    public ReactiveCommand<RxVoid, RxVoid> AddShowsCommand { get; set; }
    public ReactiveCommand<RxVoid, RxVoid> CheckForUpdatesCommand { get; set; }
    public ReactiveCommand<RxVoid, RxVoid> OpenAboutCommand { get; set; }

    public string Title
    {
        get => _title;
        set => this.RaiseAndSetIfChanged(ref _title, value);
    }

    /// <summary>
    ///     Gets the task that is running, or that the application is ready.
    /// </summary>
    public string StatusText
    {
        get => _statusText;
        private set => this.RaiseAndSetIfChanged(ref _statusText, value);
    }

    /// <summary>
    ///     Gets the latest message of the log, with its time.
    /// </summary>
    public string LastMessage
    {
        get => _lastMessage;
        private set => this.RaiseAndSetIfChanged(ref _lastMessage, value);
    }

    public bool LastMessageIsWarning
    {
        get => _lastMessageIsWarning;
        private set => this.RaiseAndSetIfChanged(ref _lastMessageIsWarning, value);
    }

    public bool LastMessageIsError
    {
        get => _lastMessageIsError;
        private set => this.RaiseAndSetIfChanged(ref _lastMessageIsError, value);
    }

    public MainWindowViewModel()
    {
        // The main window lives as long as the application, so these are never unsubscribed.
        ActiveTaskChanged += task => StatusText = task == null ? ReadyStatus : task.TrimEnd('.') + "...";
        LogFeed.Instance.Logged += OnLogged;

        ExitCommand = ReactiveCommand.Create(() => Environment.Exit(0));
        AddShowsCommand = ReactiveCommand.CreateFromTask(OpenAddShowsDialogAsync);
        CheckForUpdatesCommand = ReactiveCommand.CreateFromTask(CheckForUpdatesAsync);
        OpenAboutCommand = ReactiveCommand.CreateFromTask(OpenAboutDialogAsync);
        Title = $"TVSorter {App.CurrentVersion}";
    }

    private void OnLogged(LogEntry entry)
    {
        // Messages are logged from background threads too.
        if (!Dispatcher.UIThread.CheckAccess())
        {
            Dispatcher.UIThread.Post(() => OnLogged(entry), DispatcherPriority.Background);
            return;
        }

        LastMessage = $"{entry.Time:HH:mm:ss}: {entry.Message}";
        LastMessageIsWarning = entry.IsWarning;
        LastMessageIsError = entry.IsError;
    }

    private async Task CheckForUpdatesAsync()
    {
        // Null in the visual designer.
        var updateService = App.GetService<UpdateService>();
        if (updateService == null)
        {
            return;
        }

        // Shows in the status bar, the main window has no busy overlay.
        SetIsBusy(true, "Checking for updates");
        try
        {
            await updateService.CheckForUpdatesAsync(true);
        }
        finally
        {
            SetIsBusy(false);
        }
    }

    private async Task OpenAboutDialogAsync()
    {
        var task = App.ShowDialog(new AboutDialogViewModel(), AboutDialogViewModel.DialogTitle);
        if (task != null)
        {
            await task;
        }
    }

    private async Task OpenAddShowsDialogAsync()
    {
        var task = App.ShowDialog(App.GetRequiredService<AddShowsDialogViewModel>(), AddShowsDialogViewModel.DialogTitle);
        if(task != null)
        {
            await task;
        }
    }
}
