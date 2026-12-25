// --------------------------------------------------------------------------------------------------------------------
// <copyright company="TVSorter" file="ScanManager.cs">
//   2025 - Andrew Jackson & Nicolas Pierre
// </copyright>
// <summary>
//   Handles the scanning of files.
// </summary>
// --------------------------------------------------------------------------------------------------------------------

using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using TVSorter.Data;
using TVSorter.Model;
using TVSorter.Repository;
using TVSorter.Storage;
using TVSorter.Wrappers;

namespace TVSorter.Files;

/// <summary>
///     Handles the scanning of files.
/// </summary>
public class ScanManager : IScanManager
{
    /// <summary>
    ///     The current settings of the system.
    /// </summary>

    /// <summary>
    ///     The storage provider to use.
    /// </summary>
    private readonly IStorageProvider storageProvider;

    /// <summary>
    ///     The TV show repository.
    /// </summary>
    private readonly ITvShowRepository tvShowRepository;

    /// <summary>
    ///     The list of the TV shows.
    /// </summary>
    /// <summary>
    ///     The shows to match the files to. Loaded by the first scan, see <see cref="EnsureShowsLoadedAsync" />.
    /// </summary>
    private List<TvShow> tvShows;

    /// <summary>
    ///     Indicating whether the file counts are being refreshed or not.
    /// </summary>
    private bool refreshingFileCounts;

    /// <summary>
    ///     The list of unsuccessful matches.
    /// </summary>
    private List<string> unsuccessfulMatches;

    /// <summary>
    ///     The list of shows that have been updated as part of the search.
    /// </summary>
    private List<TvShow> updatedShows;

    /// <summary>
    ///     Whether the scan under way reports its progress, and how far it is.
    ///     The unit is a directory directly below a scanned root, typically a show's folder.
    /// </summary>
    private bool reportProgress;

    private int progressCurrent;

    private int progressTotal;

    private readonly ILogger<ScanManager> logger;

    /// <summary>
    ///     Initialises a new instance of the <see cref="ScanManager" /> class.
    /// </summary>
    /// <param name="storageProvider">
    ///     The storage provider to use.
    /// </param>
    /// <param name="tvShowRepository">
    ///     The TV show repository.
    /// </param>
    /// <param name="logger">
    ///     The logger.
    /// </param>
    public ScanManager(
        IStorageProvider storageProvider,
        ITvShowRepository tvShowRepository,
        ILogger<ScanManager> logger)
    {
        this.logger = logger;
        this.storageProvider = storageProvider;
        this.tvShowRepository = tvShowRepository;
        this.tvShowRepository.TvShowAdded += TvShowAdded;
        this.tvShowRepository.TvShowRemoved += TvShowRemoved;
        this.tvShowRepository.TvShowChanged += TvShowChanged;
    }

    /// <summary>
    ///     Refresh the specified sub directory.
    /// </summary>
    /// <param name="subDirectory">
    ///     The sub directory to refresh.
    /// </param>
    /// <param name="cancellationToken">
    ///     The cancellation token.
    /// </param>
    /// <returns>
    ///     The list of files identified during the refresh operation.
    /// </returns>
    public Task<List<FileResult>> RefreshAsync(string subDirectory, CancellationToken cancellationToken = default)
    {
        var root = new DirectoryInfoWrap(string.Concat(settings.SourceDirectory, subDirectory));
        return RefreshAsync(root, cancellationToken);
    }

    /// <summary>
    ///     Searches for files in the output directory to set the file counts.
    /// </summary>
    public Task RefreshFileCountsAsync(CancellationToken cancellationToken = default)
        => RefreshFileCountsAsync(settings.DestinationDirectories.Select(x => new DirectoryInfoWrap(x)), cancellationToken);

    /// <summary>
    ///     Resets the show of the specified result.
    /// </summary>
    /// <param name="result">
    ///     The result to modify.
    /// </param>
    /// <param name="show">
    ///     The show to set the result to.
    /// </param>
    public void ResetShow(FileResult result, TvShow show)
    {
        result.Show = show;
        var firstMatch = GetMatches(result.InputFile).FirstOrDefault();
        if (firstMatch == null)
        {
            result.Episode = null;
        }
        else
        {
            result.Episodes = ProcessEpisode(firstMatch, show).ToList();
            result.Episode = result.Episodes.FirstOrDefault();
        }
    }

    /// <summary>
    ///     Searches for new TVShows.
    /// </summary>
    /// <param name="directories">
    ///     The directories to search in.
    /// </param>
    /// <returns>
    ///     The ambiguous results of the search for user selection.
    /// </returns>
    public async Task<Dictionary<string, List<TvShow>>> SearchNewShowsAsync(
        IEnumerable<IDirectoryInfo> directories,
        CancellationToken cancellationToken = default)
    {
        var showDirs = new List<string>();
        var shows = await tvShowRepository.GetTvShowsAsync(cancellationToken);
        var existingShows = shows.Select(x => x.FolderName).ToList();

        // Add all of dirInfo's subdirectories where they don't already exist and
        // there isn't already a tv show with it as a folder name.
        foreach (var dirInfo in directories)
        {
            showDirs.AddRange(
                from dir in dirInfo.GetDirectories()
                where !showDirs.Contains(dir.Name) && !existingShows.Contains(dir.Name)
                select dir.Name);
        }

        // Sort the directories so the shows are added alphabetically.
        showDirs.Sort();

        var searchResults = new Dictionary<string, List<TvShow>>();
        foreach (var showName in showDirs)
        {
            // Search for each of the shows using the directory name as the show name.
            var results = await tvShowRepository.SearchShowAsync(showName, cancellationToken);

            // Any with only one result should be saved or where the first result is an exact match.
            if ((results.Count == 1) ||
                ((results.Count > 1) &&
                 results[0].Name.Equals(showName, StringComparison.InvariantCultureIgnoreCase)))
            {
                var show = tvShowRepository.FromSearchResult(results[0]);
                await tvShowRepository.SaveAsync(show, cancellationToken);
                logger.LogInformation("Found show {ShowName}", show.Name);
            }
            else
            {
                // Any 0 or more than 1 result should be added to the dictionary for user selection.
                searchResults.Add(showName, results);
                logger.LogInformation("Found {ResultCount} results for {ShowName}", results.Count, showName);
            }
        }

        return searchResults;
    }

    /// <summary>
    ///     Searches a destination folder for files.
    ///     This is intended to be called by the file manager.
    /// </summary>
    /// <param name="destination">
    ///     The destination directory to search.
    /// </param>
    /// <returns>
    ///     The collection of matched files.
    /// </returns>
    public async Task<List<FileResult>> SearchDestinationFolderAsync(
        IDirectoryInfo destination,
        CancellationToken cancellationToken = default)
    {
        await EnsureShowsLoadedAsync(cancellationToken);
        unsuccessfulMatches = [];
        updatedShows = [];
        reportProgress = false;

        var results = new List<FileResult>();
        await ProcessDirectoryAsync(destination, results, false, true, 0, cancellationToken);
        return results;
    }

    /// <summary>
    ///     Refresh the specified directory.
    /// </summary>
    /// <param name="directoryInfo">
    ///     The directory to refresh.
    /// </param>
    /// <returns>
    ///     The list of files identified during the refresh operation.
    /// </returns>
    internal async Task<List<FileResult>> RefreshAsync(
        IDirectoryInfo directoryInfo,
        CancellationToken cancellationToken = default)
    {
        await EnsureShowsLoadedAsync(cancellationToken);
        unsuccessfulMatches = [];
        updatedShows = [];
        BeginProgress([directoryInfo], settings.RecurseSubdirectories);
        try
        {
            var results = new List<FileResult>();
            await ProcessDirectoryAsync(directoryInfo, results, false, false, 0, cancellationToken);
            return results;
        }
        finally
        {
            reportProgress = false;
        }
    }

    /// <summary>
    ///     Searches for files in specified directories to set the file counts.
    /// </summary>
    /// <param name="directories">
    ///     The directories to search.
    /// </param>
    internal async Task RefreshFileCountsAsync(
        IEnumerable<IDirectoryInfo> directories,
        CancellationToken cancellationToken = default)
    {
        await EnsureShowsLoadedAsync(cancellationToken);
        unsuccessfulMatches = [];
        updatedShows = [];
        refreshingFileCounts = true;

        // Search all the destination directories for positive matches.
        var roots = directories.ToList();
        BeginProgress(roots, true);

        var files = new List<FileResult>();
        try
        {
            foreach (var root in roots)
            {
                await ProcessDirectoryAsync(root, files, true, false, 0, cancellationToken);
            }
        }
        finally
        {
            reportProgress = false;
        }

        // What follows has no steps to count.
        TaskProgress.Report(this, 0, 0, "Updating file counts");
        var matchedFiles = files.Where(x => !x.Incomplete).ToList();
        var unmatchedFiles = files.Where(x => x.Incomplete).ToList();

        // Log the unmatched files.
        if (unmatchedFiles.Count != 0)
        {
            logger.LogError("Unable to match {FileCount} files", unmatchedFiles.Count);
            foreach (var result in unmatchedFiles)
            {
                logger.LogError("Unable to match: {FilePath}", result.InputFile.FullName.Truncate());
            }
        }

        logger.LogInformation("Updating file counts...");

        // Get all of the matched episodes.
        var matchedEpisodes = matchedFiles.SelectMany(x => x.Episodes).ToList();

        // Get all of the shows and episodes.
        var shows = await tvShowRepository.GetTvShowsAsync(cancellationToken);
        var allEpisodes = shows.SelectMany(x => x.Episodes);

        // Count the files per episode once, rather than searching all the matches for every episode.
        var fileCounts = matchedEpisodes
            .Where(x => x != null)
            .GroupBy(x => x)
            .ToDictionary(x => x.Key, x => x.Count());

        // Update the file count of the episodes.
        foreach (var episode in allEpisodes)
        {
            episode.FileCount = fileCounts.GetValueOrDefault(episode);
        }

        logger.LogInformation("Saving file counts...");

        // Save all the shows.
        await storageProvider.SaveShowsAsync(shows, cancellationToken);
    }

    /// <summary>
    ///     Gets the matches for the specified file.
    /// </summary>
    /// <param name="file">
    ///     The file to match.
    /// </param>
    /// <returns>
    ///     The collection of matches.
    /// </returns>
    /// <summary>
    ///     Starts reporting the progress of a scan of the specified roots.
    /// </summary>
    /// <param name="roots">
    ///     The directories that are scanned.
    /// </param>
    /// <param name="recurse">
    ///     Whether their subdirectories are scanned. If not there are no steps to count.
    /// </param>
    private void BeginProgress(IEnumerable<IDirectoryInfo> roots, bool recurse)
    {
        progressCurrent = 0;
        progressTotal = recurse ? roots.Sum(CountSubdirectories) : 0;
        reportProgress = true;
        TaskProgress.Report(this, 0, progressTotal);
    }

    private int CountSubdirectories(IDirectoryInfo directory)
    {
        try
        {
            return GetSubdirectories(directory).Length;
        }
        catch (Exception)
        {
            // The scan itself reports a directory it can't read, the progress just can't count it.
            return 0;
        }
    }

    /// <summary>
    ///     Gets the subdirectories of a directory that a scan goes into.
    /// </summary>
    private IDirectoryInfo[] GetSubdirectories(IDirectoryInfo directory) => directory.GetDirectories()
        .Where(
            d => !d.DirectoryAttributes.HasFlag(FileAttributes.System) &&
                 !settings.IgnoredDirectories.Contains(d.FullName))
        .ToArray();

    private IEnumerable<Match> GetMatches(IFileInfo file)
    {
        foreach (var regex in settings.RegularExpressions)
        {
            var match = Regex.Match(file.Name, regex, RegexOptions.IgnoreCase);

            if (match.Success)
            {
                yield return match;
            }
        }
    }

    /// <summary>
    ///     Attempts to match the file name to to a show in storage.
    /// </summary>
    /// <param name="fileName">
    ///     The file name of the episode.
    /// </param>
    /// <param name="matchIndex">
    ///     The index that the season and episode were identified in the file name.
    /// </param>
    /// <param name="ignoreShowUpdate">
    ///     A value indicating whether the settings to update and lock shows should be ignored.
    /// </param>
    /// <param name="cancellationToken">
    ///     The cancellation token.
    /// </param>
    /// <returns>
    ///     The TV show that was found, null if there is none, and the name of the show as seen in the file name.
    /// </returns>
    private async Task<(TvShow Show, string ShowName)> MatchShowAsync(
        string fileName,
        int matchIndex,
        bool ignoreShowUpdate,
        CancellationToken cancellationToken)
    {
        if (matchIndex == 0)
        {
            // A season and episode number has been found but there is no show name.
            return (null, string.Empty);
        }

        var showName = fileName[..(matchIndex - 1)];

        // Replace any spacer characters with spaces
        showName = showName.RemoveSpacerChars();

        var names = new[]
        {
            showName,
            showName.RemoveSpacerChars(),
            showName.AlphaNumericOnly(),
            showName.RemoveSpecialChars(),
            showName.GetFileSafeName(),
        }.Distinct();

        var show = tvShows.FirstOrDefault(
            x => x.GetShowNames().Intersect(names, StringComparer.InvariantCultureIgnoreCase).Any());

        if (settings.AddUnmatchedShows &&
            (show == null) &&
            !ignoreShowUpdate &&
            !unsuccessfulMatches.Contains(showName))
        {
            logger.LogInformation("Attempting to add show {ShowName}", showName);

            // Attempt to add the show.
            var results = await tvShowRepository.SearchShowAsync(showName, cancellationToken);
            if (results.Count == 0)
            {
                logger.LogError("Show not found.");
                unsuccessfulMatches.Add(showName);
                return (null, showName);
            }

            // If there is only 1 result, of the name of the first result is a perfect match
            // then use it as the show.
            if ((results.Count == 1) ||
                results[0].Name.Equals(showName, StringComparison.InvariantCultureIgnoreCase))
            {
                show = await ProcessResultAsync(showName, results[0], cancellationToken);
                updatedShows.Add(show);
            }
        }

        // If Unlock matched shows is on and the show is locked.
        if (!refreshingFileCounts &&
            settings.UnlockMatchedShows &&
            (show != null) &&
            show.Locked &&
            !ignoreShowUpdate &&
            !updatedShows.Contains(show))
        {
            // Unlock and update the show.
            show.Locked = false;
            await tvShowRepository.SaveAsync(show, cancellationToken);
            await tvShowRepository.UpdateAsync(show, cancellationToken);
            updatedShows.Add(show);
        }

        if (show != null && show.LastUpdated < DateTime.Now.AddDays(-5)) 
        {
            await tvShowRepository.UpdateAsync(show, cancellationToken);
            logger.LogInformation("Updated show {ShowName} as it was last updated over 5 days ago.", show.Name);
        }

        return (show, showName);
    }

    /// <summary>
    ///     Processes the specified directory looking for episodes.
    /// </summary>
    /// <param name="directory">
    ///     The directory to search.
    /// </param>
    /// <param name="results">
    ///     The list that the identified files are added to.
    /// </param>
    /// <param name="overrideRecurse">
    ///     A value indicating whether to override the setting to recursively search subdirectories.
    /// </param>
    /// <param name="ignoreShowUpdate">
    ///     A value indicating whether the settings for updating and locked shows should be ignored.
    /// </param>
    /// <param name="depth">
    ///     How deep the directory is below the scanned root, for the progress.
    /// </param>
    /// <param name="cancellationToken">
    ///     The cancellation token.
    /// </param>
    private async Task ProcessDirectoryAsync(
        IDirectoryInfo directory,
        List<FileResult> results,
        bool overrideRecurse,
        bool ignoreShowUpdate,
        int depth,
        CancellationToken cancellationToken)
    {
        // Get the files where the extension is in the list of extensions.
        var files = directory.GetFiles().Where(file => settings.FileExtensions.Contains(file.Extension));
        foreach (var file in files)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var result = await ProcessFileAsync(file, ignoreShowUpdate, cancellationToken);
            if (result != null)
            {
                results.Add(result);
            }
        }

        // If ignore show update is on then this is being run from the FileManger as part
        // of a move or copy operation. It should add to log that it is scanning the directory.
        if (!ignoreShowUpdate)
        {
            logger.LogInformation("Scanned directory: {Directory}", directory.FullName.Truncate());
        }

        if (!settings.RecurseSubdirectories && !overrideRecurse)
        {
            return;
        }

        var dirs = GetSubdirectories(directory);
        foreach (var dir in dirs)
        {
            await ProcessDirectoryAsync(dir, results, overrideRecurse, ignoreShowUpdate, depth + 1, cancellationToken);

            // A directory directly below a scanned root is done.
            if (depth == 0 && reportProgress)
            {
                progressCurrent++;
                TaskProgress.Report(this, progressCurrent, progressTotal, dir.Name);
            }
        }
    }

    /// <summary>
    ///     Gets the necessary info from the file name and return the episode object.
    /// </summary>
    /// <param name="match">
    ///     The regular expression's match.
    /// </param>
    /// <param name="show">
    ///     The show.
    /// </param>
    /// <returns>
    ///     The episode objects that have been matched.
    /// </returns>
    private static IEnumerable<Episode> ProcessEpisode(Match match, TvShow show)
    {
        var season = match.Groups["S"];
        var episode = match.Groups["E"];
        var year = match.Groups["Y"];
        var month = match.Groups["M"];
        var day = match.Groups["D"];

        if (show == null)
        {
            yield break;
        }

        // Determine if the match was a season/episode or a date.
        if (season.Success && episode.Success)
        {
            var seasonNum = int.Parse(season.ToString());

            // There is the possibility of multiple episodes being matches
            foreach (Capture episodeGroup in match.Groups["E"].Captures.Cast<Capture>())
            {
                var episodeNum = int.Parse(episodeGroup.ToString());
                yield return show.Episodes.FirstOrDefault(
                    x => (x.EpisodeNumber == episodeNum) && (x.SeasonNumber == seasonNum));
            }
        }
        else if (year.Success && month.Success && day.Success)
        {
            var date = DateTime.Parse(string.Concat(year, "-", month, "-", day));
            yield return show.Episodes.FirstOrDefault(x => x.FirstAir.Equals(date));
        }
        else
        {
            throw new Exception("Invalid regular expression.");
        }
    }

    /// <summary>
    ///     Processes the specified file, overriding the show and episode search.
    /// </summary>
    /// <param name="file">
    ///     The file to process.
    /// </param>
    /// <param name="ignoreShowUpdate">
    ///     A value indicating whether the settings to update and lock shows should be ignored.
    /// </param>
    /// <returns>
    ///     The results of the file process.
    /// </returns>
    private async Task<FileResult> ProcessFileAsync(IFileInfo file, bool ignoreShowUpdate, CancellationToken cancellationToken)
    {
        // Attempt to match to a regular express
        var matches = GetMatches(file);
        FileResult emptyResult = null;


        // Try to resolve an result
        foreach (var match in matches)
        {
            var (show, showname) = await MatchShowAsync(file.Name, match.Index, ignoreShowUpdate, cancellationToken);
            Episode episode = null;
            IList<Episode> episodes = null;

            if (show != null)
            {
                episodes = ProcessEpisode(match, show).ToList();
                if (episodes.Count > 0)
                {
                    episode = episodes.First();
                }

                return new FileResult
                {
                    Episode = episode,
                    Episodes = episodes,
                    InputFile = file,
                    Show = show,
                    ShowName = showname,
                };
            }

            emptyResult = new FileResult
            {
                Episode = episode,
                Episodes = episodes,
                InputFile = file,
                Show = show,
                ShowName = showname,
            };
        }

        return emptyResult;
    }

    /// <summary>
    ///     Processes a TVShow result.
    /// </summary>
    /// <param name="showName">
    ///     The name of the show.
    /// </param>
    /// <param name="result">
    ///     The matched result.
    /// </param>
    /// <returns>
    ///     The matched TV Show.
    /// </returns>
    private async Task<TvShow> ProcessResultAsync(string showName, TvShow result, CancellationToken cancellationToken)
    {
        // See if we already have the show under the same TVDB.
        var show = tvShows.FirstOrDefault(x => x.Equals(result));
        if (show != null)
        {
            logger.LogInformation("{AlternateName} matched as {ShowName}. Adding alternate name.", showName, show.Name);
            show.AlternateNames.Add(showName);
            await tvShowRepository.SaveAsync(show, cancellationToken);
            return show;
        }

        logger.LogInformation("Matched {ShowName} as a new show. Adding and updating...", showName);

        // Doesn't exist with the same TVDB. Add a new show and update.
        show = tvShowRepository.FromSearchResult(result);
        await tvShowRepository.SaveAsync(show, cancellationToken);
        await tvShowRepository.UpdateAsync(show, cancellationToken);

        // Saving the show raised TvShowAdded, which already added it.
        if (!tvShows.Contains(show))
        {
            tvShows.Add(show);
        }
        return show;
    }

    /// <summary>
    ///     Handles a TV show being changed.
    /// </summary>
    /// <param name="sender">The sender of the event.</param>
    /// <param name="e">The arguments of the event.</param>
    private void TvShowChanged(object sender, TvShowEventArgs e)
    {
        // Not loaded yet: loading them later gets the show as it is then.
        if (tvShows == null)
        {
            return;
        }

        if (tvShows.Contains(e.TvShow))
        {
            tvShows.Remove(e.TvShow);
        }

        tvShows.Add(e.TvShow);
    }

    /// <summary>
    ///     Handles a TV show being added.
    /// </summary>
    /// <param name="sender">The sender of the event.</param>
    /// <param name="e">The arguments of the event.</param>
    private void TvShowAdded(object sender, TvShowEventArgs e)
    {
        tvShows?.Add(e.TvShow);
    }

    /// <summary>
    ///     Handles a TV show being removed.
    /// </summary>
    /// <param name="sender">The sender of the event.</param>
    /// <param name="e">The arguments of the event.</param>
    private void TvShowRemoved(object sender, TvShowEventArgs e)
    {
        if (tvShows != null && tvShows.Contains(e.TvShow))
        {
            tvShows.Remove(e.TvShow);
        }
    }

    /// <summary>
    ///     Gets the settings. Read from the provider every time: loading the settings replaces them.
    /// </summary>
    private Settings settings => storageProvider.Settings;

    /// <summary>
    ///     Loads the shows the first time a scan needs them.
    /// </summary>
    private async Task EnsureShowsLoadedAsync(CancellationToken cancellationToken)
        => tvShows ??= await tvShowRepository.GetTvShowsAsync(cancellationToken);
}
