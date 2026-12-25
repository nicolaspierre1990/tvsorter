// --------------------------------------------------------------------------------------------------------------------
// <copyright file="FileManagerTests.cs" company="TVSorter">
//   2025 - Andrew Jackson & Nicolas Pierre
// </copyright>
// <summary>
//   Tests for the
// </summary>
// --------------------------------------------------------------------------------------------------------------------

using Microsoft.Extensions.Logging.Abstractions;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AwesomeAssertions;
using NSubstitute;
using TVSorter.Files;
using TVSorter.Model;
using TVSorter.Wrappers;
using Xunit;

namespace TVSorter.Test;

/// <summary>
///     Tests for the <see cref="FileManager" />.
/// </summary>
public class FileManagerTests : ManagerTestBase
{
    /// <summary>
    ///     Sets up the tests in the fixture.
    /// </summary>
    public FileManagerTests()
    {
        Setup();
        var scanManager = Substitute.For<IScanManager>();
        scanManager.SearchDestinationFolderAsync(default, default).ReturnsForAnyArgs(_ => new List<FileResult>());
        var fileResultManager = new FileResultManager(StorageProvider);
        fileManager = new FileManager(StorageProvider, scanManager, fileResultManager, NullLogger<FileManager>.Instance);
    }

    /// <summary>
    ///     The file manager the tests are performed on.
    /// </summary>
    private readonly FileManager fileManager;

    /// <summary>
    ///     A file system can give a file without a directory. Such a file is still moved.
    /// </summary>
    [Fact]
    public async Task AFileWithoutADirectoryIsMoved()
    {
        StorageProvider.Settings.DeleteEmptySubdirectories = true;
        StorageProvider.Settings.OverwriteKeywords = [];
        var file = CreateTestFile(Root, "alpha.s01e01.avi")[0];
        file.Directory.Returns((IDirectoryInfo)null);
        var result = new FileResult { Checked = true, Show = TestShows.First(), InputFile = file };
        result.Episode = result.Show.Episodes.First();
        result.Episodes = [result.Episode];

        var destinationFile = Substitute.For<IFileInfo>();
        destinationFile.FullName.Returns("the destination");
        destinationFile.Name.Returns("the destination");
        destinationFile.Directory.Returns((IDirectoryInfo)null);
        destinationFile.Exists.Returns(false);
        Root.GetFile(Arg.Any<string>()).Returns(destinationFile);

        await fileManager.ProcessFilesAsync([result], FileManager.SortType.Move, Root, cancellationToken: TestContext.Current.CancellationToken);

        file.Received(1).MoveTo("the destination");
        result.Episode.FileCount.Should().Be(1);
    }

    /// <summary>
    ///     Tests that a destination file that already exists is skipped, and replaced when overwriting.
    /// </summary>
    [Fact]
    public async Task ExistingDestinationIsSkippedUnlessOverwriting()
    {
        var file = CreateTestFile(Root, "alpha.s01e01.avi")[0];
        var result = new FileResult { Checked = true, Show = TestShows.First(), InputFile = file };
        result.Episode = result.Show.Episodes.First();
        result.Episodes = new List<Episode> { result.Episode };
        var fileCount = result.Episode.FileCount;

        var alphaFolder = CreateTestDirectory(Root, "Alpha Folder")[0];
        var seasonOne = CreateTestDirectory(alphaFolder, "Season 1")[0];
        seasonOne.Exists.Returns(false);
        var episodeFile = CreateTestFile(seasonOne, "Alpha.Show.S01E01.Episode.One.(1).avi")[0];
        episodeFile.Exists.Returns(true);
        Root.GetFile(Arg.Any<string>()).Returns(episodeFile);

        await fileManager.ProcessFilesAsync(new List<FileResult> { result }, FileManager.SortType.Move, Root, cancellationToken: TestContext.Current.CancellationToken);

        episodeFile.DidNotReceive().Delete();
        file.DidNotReceive().MoveTo(Arg.Any<string>());
        await StorageProvider.DidNotReceive().SaveEpisodeAsync(result.Episode, Arg.Any<CancellationToken>());

        await fileManager.ProcessFilesAsync(new List<FileResult> { result }, FileManager.SortType.Move, Root, overwrite: true, cancellationToken: TestContext.Current.CancellationToken);

        episodeFile.Received(1).Delete();
        file.Received(1).MoveTo(episodeFile.FullName);
        await StorageProvider.Received(1).SaveEpisodeAsync(result.Episode, Arg.Any<CancellationToken>());
        result.Episode.FileCount.Should().Be(fileCount, "a replaced file was already counted");
    }

    /// <summary>
    ///     Tests the creation of the output directory.
    /// </summary>
    [Fact]
    public async Task FileCopyMove()
    {
        var file = CreateTestFile(Root, "alpha.s01e01.avi")[0];
        var result = new FileResult { Checked = true, Show = TestShows.First(), InputFile = file };
        result.Episode = result.Show.Episodes.First();
        result.Episodes = new List<Episode> { result.Episode };

        IDirectoryInfo seasonOne = null;

        Root.GetFile(Arg.Any<string>())
            .Returns(
                x =>
                {
                    var path = x.Arg<string>();

                    // Check that the path is as expected
                    var expectedPath = string.Format(
                        "Alpha Folder{0}Season 1{0}Alpha.Show.S01E01.Episode.One.(1).avi",
                        Path.DirectorySeparatorChar);
                    path.Should().Be(expectedPath, "The path is incorrect.");

                    // Return the correct file.
                    var alphaFolder = CreateTestDirectory(Root, "Alpha Folder")[0];
                    seasonOne = CreateTestDirectory(alphaFolder, "Season 1")[0];
                    seasonOne.Exists.Returns(false);
                    var episodeFile = CreateTestFile(seasonOne, "Alpha.Show.S01E01.Episode.One.(1).avi")[0];
                    episodeFile.Exists.Returns(false);
                    return episodeFile;
                });

        await fileManager.ProcessFilesAsync(new List<FileResult> { result }, FileManager.SortType.Copy, Root, cancellationToken: TestContext.Current.CancellationToken);

        // Check that seasonOne has been created.
        seasonOne.Should().NotBeNull("The Season One folder should have been created.");

        // Check that there was a call to its create method.
        seasonOne.Received(1).Create();

        // Copy the files.
        file.Received(1)
            .CopyTo(
                string.Format(
                    "TV{0}Alpha Folder{0}Season 1{0}Alpha.Show.S01E01.Episode.One.(1).avi",
                    Path.DirectorySeparatorChar));

        // Check that the episode was saved.
        await StorageProvider.Received(1).SaveEpisodeAsync(result.Episode, Arg.Any<CancellationToken>());
        StorageProvider.ClearReceivedCalls();

        // Move the files
        await fileManager.ProcessFilesAsync(new List<FileResult> { result }, FileManager.SortType.Move, Root, cancellationToken: TestContext.Current.CancellationToken);

        // Should be one call to seasonOne Create since it should have been recreated.
        seasonOne.Received(1).Create();

        // Should be one call to MoveTo with the new directory path.
        file.Received(1)
            .MoveTo(
                string.Format(
                    "TV{0}Alpha Folder{0}Season 1{0}Alpha.Show.S01E01.Episode.One.(1).avi",
                    Path.DirectorySeparatorChar));

        // Check that the episode was saved.
        await StorageProvider.Received(1).SaveEpisodeAsync(result.Episode, Arg.Any<CancellationToken>());
    }
}
