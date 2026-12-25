using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using System;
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
    /// <summary>
    ///     Checks for a newer version. If there is one, asks whether to install it, and if so
    ///     downloads it and restarts the application. A failure is logged, it never stops the application.
    /// </summary>
    public async Task CheckForUpdatesAsync()
    {
        var repositoryUrl = configuration["updates:repositoryUrl"];
        if (string.IsNullOrWhiteSpace(repositoryUrl))
        {
            return;
        }

        try
        {
            var manager = new UpdateManager(new GithubSource(repositoryUrl, null, false));
            if (!manager.IsInstalled)
            {
                logger.LogDebug("Not checking for updates, this copy was not installed by the installer");
                return;
            }

            var update = await manager.CheckForUpdatesAsync();
            if (update == null)
            {
                logger.LogInformation("TVSorter {Version} is up to date", manager.CurrentVersion);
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

            await manager.DownloadUpdatesAsync(update);
            manager.ApplyUpdatesAndRestart(update);
        }
        catch (Exception ex)
        {
            // For example no network, or no release published yet.
            logger.LogWarning(ex, "Unable to check for updates");
        }
    }
}
