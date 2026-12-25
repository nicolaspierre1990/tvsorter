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
        var fileResultManager = new FileResultManager(StorageProvider);
        fileManager = new FileManager(StorageProvider, scanManager, fileResultManager, NullLogger<FileManager>.Instance);
    }

    /// <summary>
    ///     The file manager the tests are performed on.
    /// </summary>
    private readonly FileManager fileManager;

    /// <summary>
    ///     Tests that a destination file that already exists is skipped, and replaced when overwriting.
    /// </summary>
    [Fact]
    public void ExistingDestinationIsSkippedUnlessOverwriting()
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

        fileManager.ProcessFiles(new List<FileResult> { result }, FileManager.SortType.Move, Root);

        episodeFile.DidNotReceive().Delete();
        file.DidNotReceive().MoveTo(Arg.Any<string>());
        StorageProvider.DidNotReceive().SaveEpisode(result.Episode);

        fileManager.ProcessFiles(new List<FileResult> { result }, FileManager.SortType.Move, Root, overwrite: true);

        episodeFile.Received(1).Delete();
        file.Received(1).MoveTo(episodeFile.FullName);
        StorageProvider.Received(1).SaveEpisode(result.Episode);
        result.Episode.FileCount.Should().Be(fileCount, "a replaced file was already counted");
    }

    /// <summary>
    ///     Tests the creation of the output directory.
    /// </summary>
    [Fact]
    public void FileCopyMove()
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

        fileManager.ProcessFiles(new List<FileResult> { result }, FileManager.SortType.Copy, Root);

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
        StorageProvider.Received(1).SaveEpisode(result.Episode);
        StorageProvider.ClearReceivedCalls();

        // Move the files
        fileManager.ProcessFiles(new List<FileResult> { result }, FileManager.SortType.Move, Root);

        // Should be one call to seasonOne Create since it should have been recreated.
        seasonOne.Received(1).Create();

        // Should be one call to MoveTo with the new directory path.
        file.Received(1)
            .MoveTo(
                string.Format(
                    "TV{0}Alpha Folder{0}Season 1{0}Alpha.Show.S01E01.Episode.One.(1).avi",
                    Path.DirectorySeparatorChar));

        // Check that the episode was saved.
        StorageProvider.Received(1).SaveEpisode(result.Episode);
    }
}
