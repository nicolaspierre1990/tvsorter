using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using System;
using System.Threading;
using System.Threading.Tasks;
using Velopack;
using Velopack.Sources;

namespace TVSorter.Ui.Services;

/// <summary>
///     Checks the releases of the project for a newer version and installs it.
///     Only an installed copy can update itself, a copy run from a build folder does nothing.
/// </summary>
public sealed class UpdateService(IConfiguration configuration, ILogger<UpdateService> logger)
{
    private const string DialogTitle = "Check for Updates";

    // One check at a time: the check at startup can still be running when the menu item is used.
    private readonly SemaphoreSlim _checking = new(1, 1);

    /// <summary>
    ///     Checks for a newer version. If there is one, asks whether to install it, and if so
    ///     downloads it and restarts the application. A failure is logged, it never stops the application.
    /// </summary>
    /// <param name="reportResult">
    ///     True when the user asked for the check: every outcome is then shown in a dialog, also
    ///     that there is no update or that the check failed. False for the check at startup, which
    ///     only shows a dialog when there is an update.
    /// </param>
    public async Task CheckForUpdatesAsync(bool reportResult = false)
    {
        await _checking.WaitAsync();
        try
        {
            var repositoryUrl = configuration["updates:repositoryUrl"];
            if (string.IsNullOrWhiteSpace(repositoryUrl))
            {
                await ReportAsync(reportResult, "No location to get updates from is configured.");
                return;
            }

            var manager = new UpdateManager(new GithubSource(repositoryUrl, null, false));
            if (!manager.IsInstalled)
            {
                logger.LogDebug("Not checking for updates, this copy was not installed by the installer");
                await ReportAsync(reportResult,
                    "This copy of TVSorter was not installed by the installer, so it can't update itself.");
                return;
            }

            var update = await manager.CheckForUpdatesAsync();
            if (update == null)
            {
                logger.LogInformation("TVSorter {Version} is up to date", manager.CurrentVersion);
                await ReportAsync(reportResult, $"TVSorter {manager.CurrentVersion} is up to date.");
                return;
            }

            var newVersion = update.TargetFullRelease.Version;
            logger.LogInformation("TVSorter {Version} is available", newVersion);

            var message = $"TVSorter {newVersion} is available, you have {manager.CurrentVersion}.\n\n" +
                          "Download it and restart TVSorter now?";
            if (!await App.ConfirmAsync("Update Available", message, "Update"))
            {
                return;
            }

            logger.LogInformation("Downloading TVSorter {Version}", newVersion);
            await manager.DownloadUpdatesAsync(update);
            manager.ApplyUpdatesAndRestart(update);
        }
        catch (Exception ex)
        {
            // For example no network, or no release published yet.
            logger.LogWarning(ex, "Unable to check for updates");
            await ReportAsync(reportResult,
                $"Unable to check for updates: {ex.Message}\n\nThe Logs tab has the details.");
        }
        finally
        {
            _checking.Release();
        }
    }

    private static Task ReportAsync(bool reportResult, string message)
        => reportResult ? App.ShowMessageAsync(DialogTitle, message) : Task.CompletedTask;
}
