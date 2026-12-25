using System;
using System.IO;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using ReactiveUI;
using TVSorter.Storage;

namespace TVSorter.Ui.ViewModels;

public class SplashScreenViewModel : ViewModelBase
{
    private readonly ILogger<SplashScreenViewModel> _logger;
    private readonly IStorageProvider _storageProvider;
    private int _progressValue;
    private string _progressText = "Initializing...";

    public SplashScreenViewModel(ILogger<SplashScreenViewModel> logger, IStorageProvider storageProvider)
    {
        _logger = logger;
        _storageProvider = storageProvider;
    }

    public int ProgressValue
    {
        get => _progressValue;
        set => this.RaiseAndSetIfChanged(ref _progressValue, value);
    }

    public string ProgressText
    {
        get => _progressText;
        set => this.RaiseAndSetIfChanged(ref _progressText, value);
    }

    public string Version => App.CurrentVersion;

    public string Copyright => $"� 2012 - {DateTime.Now.Year}";

    public async Task InitializeAsync()
    {
        try
        {
            ProgressValue = 25;
            ProgressText = "Loading DataProvider";
            _logger.LogInformation("Loading DataProvider");

            // Creates the database if there is none yet and loads the settings. Off the UI thread:
            // SQLite does its work synchronously, also behind the async methods.
            await Task.Run(() => _storageProvider.InitialiseAsync());

            ProgressValue = 80;
            ProgressText = "Loading Data";
            _logger.LogInformation("Loading data");

            await Task.Delay(100);

            ProgressValue = 95;
            ProgressText = "Loading UI";
            _logger.LogInformation("Loading UI");

            await Task.Delay(100);

            ProgressValue = 100;
            ProgressText = "Complete";
            _logger.LogInformation("Initialization complete");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during initialization");
            ProgressText = "Initialization failed";
            throw;
        }
    }
}
