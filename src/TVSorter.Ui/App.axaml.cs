using System;
using System.Reflection;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Microsoft.Extensions.DependencyInjection;
using TVSorter.Ui.Services;
using TVSorter.Ui.ViewModels;
using TVSorter.Ui.Views;

namespace TVSorter.Ui;

public partial class App : Application
{
    /// <summary>
    ///     Gets or sets the application's services, built in <see cref="Program" />.
    ///     Null in the visual designer, which doesn't run it.
    /// </summary>
    public static IServiceProvider? Services { get; set; }

    /// <summary>
    ///     Gets a service, or null if it isn't registered or there are no services, as in the designer.
    /// </summary>
    public static T? GetService<T>() where T : class => Services?.GetService<T>();

    /// <summary>
    ///     Gets a service that must be registered.
    /// </summary>
    public static T GetRequiredService<T>() where T : notnull
        => (Services ?? throw new InvalidOperationException("The application's services are not built yet."))
            .GetRequiredService<T>();

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            // Show splash screen first
            ShowSplashScreenAndInitialize(desktop);
        }

        base.OnFrameworkInitializationCompleted();
    }

    private async void ShowSplashScreenAndInitialize(IClassicDesktopStyleApplicationLifetime desktop)
    {
        try
        {
            var splashViewModel = GetService<SplashScreenViewModel>();
            if (splashViewModel == null)
            {
                throw new InvalidOperationException("SplashScreenViewModel is not registered in DI container");
            }

            var splashScreen = new SplashScreenView
            {
                DataContext = splashViewModel
            };

            splashScreen.Show();

            // Initialize in background
            await splashViewModel.InitializeAsync();

            // Small delay to show completion
            await Task.Delay(500);

            // The log view model is the first subscriber to the library's log, which caches its
            // messages until then. Created now, the log holds everything, also when the Logs tab is
            // opened late and other subscribers, such as the busy overlay, have come and gone.
            GetRequiredService<LogViewModel>();

            // Create main window
            var mainWindow = new MainWindow
            {
                DataContext = new MainWindowViewModel()
            };

            // Set as main window and show
            desktop.MainWindow = mainWindow;
            mainWindow.Show();

            // Close splash screen
            splashScreen.Close();

            // Not awaited: the check runs while the application is in use, and asks before it updates.
            _ = GetRequiredService<UpdateService>().CheckForUpdatesAsync();
        }
        catch (Exception ex)
        {
            // Log error and show main window anyway
            Console.WriteLine($"Error during splash screen initialization: {ex}");
            
            // Fallback to main window
            desktop.MainWindow = new MainWindow
            {
                DataContext = new MainWindowViewModel()
            };
            desktop.MainWindow.Show();
        }
    }

    public static Task? ShowDialog(object data, string dialogTitle, Window? owner = null, EventHandler? onClosedAction = null)
    {
        if (owner == null)
        {
            if (Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime { MainWindow: { } mainWindow })
                owner = mainWindow;
            else
                return null;
        }

        var dialog = CreateViewForViewModel(data) as Window;
        if (dialog is not null)
        {
            dialog.DataContext = data;
            dialog.Title = dialogTitle;
            
            if (onClosedAction != null)
            {
                dialog.Closed += onClosedAction;
            }

            return dialog.ShowDialog(owner);
        }

        return null;
    }

    /// <summary>
    ///     Asks the user to confirm an action.
    /// </summary>
    /// <returns>True if the action was confirmed, false if the dialog was cancelled or closed.</returns>
    public static async Task<bool> ConfirmAsync(string title, string message, string confirmText = "OK")
    {
        var viewModel = new ConfirmDialogViewModel(message, confirmText);
        var task = ShowDialog(viewModel, title);
        if (task == null)
        {
            return false;
        }

        await task;
        return viewModel.Confirmed;
    }

    /// <summary>
    ///     Shows a message with a single button to close it.
    /// </summary>
    public static async Task ShowMessageAsync(string title, string message)
    {
        var task = ShowDialog(new ConfirmDialogViewModel(message, "OK", false), title);
        if (task != null)
        {
            await task;
        }
    }

    /// <summary>
    ///     Asks the user for a line of text.
    /// </summary>
    /// <returns>The entered text, or null if the dialog was cancelled or closed.</returns>
    public static async Task<string?> InputAsync(string title, string prompt)
    {
        if (Current?.ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime { MainWindow: { } mainWindow })
        {
            return null;
        }

        var dialog = new InputDialog
        {
            Title = title,
            DataContext = new InputDialogViewModel { Prompt = prompt }
        };

        return await dialog.ShowDialog<string?>(mainWindow);
    }

    public static Task CloseDialog(object data, bool result = true)
    {
        if (Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime { MainWindow: { } mainWindow })
        {
            foreach (var window in mainWindow.OwnedWindows)
            {
                if (window.DataContext == data)
                {
                    window.Close(result);
                    return Task.CompletedTask;
                }
            }
        }
        return Task.CompletedTask;
    }

    public static object? CreateViewForViewModel(object data)
    {
        var dataTypeName = data.GetType().FullName;
        if (string.IsNullOrEmpty(dataTypeName) || !dataTypeName.Contains(".ViewModels.", StringComparison.Ordinal))
            return null;

        var viewTypeName = dataTypeName.Replace("ViewModel", "View", StringComparison.Ordinal);
        var viewType = Type.GetType(viewTypeName);
        if (viewType != null)
            return Activator.CreateInstance(viewType);

        return null;
    }

    public static string CurrentVersion
    {
        get
        {
            var version = Assembly.GetEntryAssembly()?.GetName().Version ?? new System.Version(0, 0, 0, 0);
            return $"v{version.Major}.{version.Minor}.{version.Build}";
        }
    }
}