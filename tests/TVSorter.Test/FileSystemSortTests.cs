using Microsoft.Extensions.Logging.Abstractions;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AwesomeAssertions;
using NSubstitute;
using TVSorter.Data;
using TVSorter.Files;
using TVSorter.Model;
using TVSorter.Repository;
using TVSorter.Storage;
using TVSorter.Wrappers;
using Xunit;

namespace TVSorter.Test;

/// <summary>
///     Scans and sorts real files in a temporary directory, with the real scan manager, file manager
///     and file result manager. Only the storage and TheTVDB are substituted.
/// </summary>
public sealed class FileSystemSortTests : IDisposable
{
    private readonly TempDirectory temp = new();

    private readonly IStorageProvider storageProvider = Substitute.For<IStorageProvider>();

    private readonly IDataProvider dataProvider = Substitute.For<IDataProvider>();

    private readonly Settings settings;

    private readonly TvShow alpha;

    private readonly ScanManager scanManager;

    private readonly FileResultManager fileResultManager;

    private readonly FileManager fileManager;

    private readonly string source;

    private readonly string destination;

    public FileSystemSortTests()
    {
        source = temp.CreateDirectory("source");
        destination = temp.CreateDirectory("destination");

        settings = Settings.GetDefault();
        settings.SourceDirectory = source;
        settings.DefaultDestinationDirectory = destination;
        settings.DestinationDirectories = [destination];
        settings.FileExtensions = [".avi"];
        settings.IgnoredDirectories = [];
        settings.OverwriteKeywords = ["repack"];
        settings.RecurseSubdirectories = true;
        settings.AddUnmatchedShows = false;
        settings.RenameIfExists = false;
        settings.DeleteEmptySubdirectories = false;
        settings.DefaultOutputFormat = Path.Combine("{FName}", "Season {SNum(1)}", "{SName(.)}.S{SNum(2)}E{ENum(2)}{Ext}");
        storageProvider.Settings.Returns(settings);

        alpha = new TvShow
        {
            TvdbId = 1,
            Name = "Alpha",
            FolderName = "Alpha",
            AlternateNames = [],
            LastUpdated = DateTime.Now,
            Episodes =
            [
                new Episode { TvdbId = "11", SeasonNumber = 1, EpisodeNumber = 1, Name = "One" },
                new Episode { TvdbId = "12", SeasonNumber = 1, EpisodeNumber = 2, Name = "Two" },
            ],
        };
        storageProvider.LoadTvShowsAsync(Arg.Any<CancellationToken>()).Returns(_ => new List<TvShow> { alpha });

        var repository = new TvShowRepository(storageProvider, dataProvider, NullLogger<TvShowRepository>.Instance);
        scanManager = new ScanManager(storageProvider, repository, NullLogger<ScanManager>.Instance);
        fileResultManager = new FileResultManager(storageProvider);
        fileManager = new FileManager(storageProvider, scanManager, fileResultManager, NullLogger<FileManager>.Instance);
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <summary>
    ///     Gets where the first episode of Alpha is sorted to.
    /// </summary>
    private string SortedEpisodeOne => Path.Combine(destination, "Alpha", "Season 1", "Alpha.S01E01.avi");

    public void Dispose() => temp.Dispose();

    /// <summary>
    ///     Scans the source directory.
    /// </summary>
    private Task<List<FileResult>> ScanAsync() => scanManager.RefreshAsync(Path.DirectorySeparatorChar.ToString(), Token);

    [Fact]
    public async Task AScanFindsTheFilesInTheSourceDirectoryAndBelow()
    {
        temp.CreateFile("source", "alpha.s01e01.avi");
        temp.CreateFile("source", "Downloads", "alpha.s01e02.avi");
        temp.CreateFile("source", "alpha.s01e01.txt");
        temp.CreateFile("source", "notes.avi");

        var results = await ScanAsync();

        results.Select(x => x.InputFile.Name).Should().BeEquivalentTo("alpha.s01e01.avi", "alpha.s01e02.avi");
        results.Should().OnlyContain(x => x.Show == alpha && !x.Incomplete);
        results.Single(x => x.InputFile.Name == "alpha.s01e02.avi").Episode.Should().BeSameAs(alpha.Episodes[1]);
    }

    [Fact]
    public async Task AnIgnoredDirectoryIsNotScanned()
    {
        temp.CreateFile("source", "alpha.s01e01.avi");
        temp.CreateFile("source", "Samples", "alpha.s01e02.avi");
        settings.IgnoredDirectories = [Path.Combine(source, "Samples")];

        var results = await ScanAsync();

        results.Select(x => x.InputFile.Name).Should().Equal("alpha.s01e01.avi");
    }

    [Fact]
    public async Task AMoveSortsTheFileAndCountsIt()
    {
        var file = temp.CreateFile("source", "alpha.s01e01.avi");
        var results = await ScanAsync();
        fileManager.DestinationExists(results[0]).Should().BeFalse();

        await fileManager.MoveFileAsync(results, cancellationToken: Token);

        File.Exists(file).Should().BeFalse();
        File.ReadAllText(SortedEpisodeOne).Should().Be("content of alpha.s01e01.avi");
        alpha.Episodes[0].FileCount.Should().Be(1);
        alpha.Episodes[0].OriginalFileName.Should().Be("alpha.s01e01.avi");
        await storageProvider.Received(1).SaveEpisodeAsync(alpha.Episodes[0], Arg.Any<CancellationToken>());
        Directory.Exists(source).Should().BeTrue();
    }

    [Fact]
    public async Task ACopyLeavesTheFileWhereItWas()
    {
        var file = temp.CreateFile("source", "alpha.s01e01.avi");
        var results = await ScanAsync();

        await fileManager.CopyFileAsync(results, cancellationToken: Token);

        File.Exists(file).Should().BeTrue();
        File.Exists(SortedEpisodeOne).Should().BeTrue();
        alpha.Episodes[0].FileCount.Should().Be(1);
    }

    [Fact]
    public async Task AFileThatIsAlreadyThereIsOnlyReplacedWhenAsked()
    {
        temp.CreateFile("source", "alpha.s01e01.avi");
        Directory.CreateDirectory(Path.GetDirectoryName(SortedEpisodeOne)!);
        File.WriteAllText(SortedEpisodeOne, "the one that was there");
        alpha.Episodes[0].FileCount = 1;
        var results = await ScanAsync();
        fileManager.DestinationExists(results[0]).Should().BeTrue();

        await fileManager.MoveFileAsync(results, cancellationToken: Token);
        File.ReadAllText(SortedEpisodeOne).Should().Be("the one that was there");
        File.Exists(results[0].InputFile.FullName).Should().BeTrue();

        await fileManager.MoveFileAsync(results, overwrite: true, cancellationToken: Token);
        File.ReadAllText(SortedEpisodeOne).Should().Be("content of alpha.s01e01.avi");
        alpha.Episodes[0].FileCount.Should().Be(1, "the replaced file was already counted");
    }

    [Fact]
    public async Task AResultWithoutAShowHasNoDestinationAndIsNotSorted()
    {
        var file = temp.CreateFile("source", "unknown.s01e01.avi");
        var results = await ScanAsync();
        results.Should().ContainSingle().Which.Incomplete.Should().BeTrue();
        results[0].ShowName.Should().Be("unknown");

        fileManager.DestinationExists(results[0]).Should().BeFalse();
        await fileManager.MoveFileAsync(results, cancellationToken: Token);

        File.Exists(file).Should().BeTrue();
        Directory.GetFileSystemEntries(destination).Should().BeEmpty();
    }

    [Fact]
    public async Task AnEmptySubdirectoryIsDeletedAfterAMoveButNotTheSourceDirectory()
    {
        settings.DeleteEmptySubdirectories = true;
        temp.CreateFile("source", "alpha.s01e01.avi");
        temp.CreateFile("source", "Download", "alpha.s01e02.avi");
        temp.CreateFile("source", "Kept", "alpha.s01e02.avi");
        temp.CreateFile("source", "Kept", "readme.txt");
        var results = await ScanAsync();

        await fileManager.MoveFileAsync(results.Where(x => !x.InputFile.FullName.Contains("Kept")), cancellationToken: Token);

        Directory.Exists(Path.Combine(source, "Download")).Should().BeFalse("it is empty now");
        Directory.Exists(Path.Combine(source, "Kept")).Should().BeTrue("it still has files");
        Directory.Exists(source).Should().BeTrue("the source directory itself is never deleted");
    }

    [Fact]
    public async Task ASubdirectoryThatStillHasASubdirectoryIsKept()
    {
        settings.DeleteEmptySubdirectories = true;
        temp.CreateFile("source", "Outer", "alpha.s01e01.avi");
        temp.CreateFile("source", "Outer", "Inner", "readme.txt");
        var results = await ScanAsync();

        await fileManager.MoveFileAsync(results, cancellationToken: Token);

        File.Exists(SortedEpisodeOne).Should().BeTrue();
        File.Exists(Path.Combine(source, "Outer", "Inner", "readme.txt")).Should().BeTrue();
    }

    [Fact]
    public async Task TheSourceDirectoryIsKeptWhenItsLastFileIsMoved()
    {
        settings.DeleteEmptySubdirectories = true;
        temp.CreateFile("source", "alpha.s01e01.avi");
        var results = await ScanAsync();

        await fileManager.MoveFileAsync(results, cancellationToken: Token);

        File.Exists(SortedEpisodeOne).Should().BeTrue();
        Directory.Exists(source).Should().BeTrue();
        Directory.GetFileSystemEntries(source).Should().BeEmpty();
    }

    [Fact]
    public async Task AnEpisodeThatIsThereAsAnotherKindOfFileIsNotRenamed()
    {
        settings.RenameIfExists = true;
        settings.FileExtensions = [".avi", ".mkv"];
        var existing = temp.CreateFile("destination", "Alpha", "Season 1", "alpha.s01e01.old.mkv");
        var file = temp.CreateFile("source", "alpha.s01e01.avi");
        var results = await ScanAsync();

        await fileManager.MoveFileAsync(results, cancellationToken: Token);

        File.Exists(existing).Should().BeTrue();
        File.Exists(file).Should().BeFalse();
        File.ReadAllText(SortedEpisodeOne).Should().Be("content of alpha.s01e01.avi");
    }

    [Fact]
    public async Task AnEpisodeThatIsThereTwiceIsNotRenamed()
    {
        settings.RenameIfExists = true;
        var first = temp.CreateFile("destination", "Alpha", "Season 1", "alpha.s01e01.first.avi");
        var second = temp.CreateFile("destination", "Alpha", "Season 1", "alpha.s01e01.second.avi");
        temp.CreateFile("source", "alpha.s01e01.avi");
        var results = await ScanAsync();

        await fileManager.MoveFileAsync(results, cancellationToken: Token);

        // Two files can't both get the name, so they are left and the new file is sorted.
        File.Exists(first).Should().BeTrue();
        File.Exists(second).Should().BeTrue();
        File.ReadAllText(SortedEpisodeOne).Should().Be("content of alpha.s01e01.avi");
    }

    [Fact]
    public async Task AnEpisodeThatIsThereUnderItsNameIsLeftAlone()
    {
        settings.RenameIfExists = true;
        temp.CreateFile("destination", "Alpha", "Season 1", "Alpha.S01E01.avi");
        var file = temp.CreateFile("source", "alpha.s01e01.avi");
        var results = await ScanAsync();

        await fileManager.MoveFileAsync(results, cancellationToken: Token);

        File.ReadAllText(SortedEpisodeOne).Should().Be("content of Alpha.S01E01.avi");
        File.Exists(file).Should().BeTrue();
    }

    [Fact]
    public async Task AFileThatIsAlreadyInItsPlaceIsNotReplacedByItself()
    {
        // The source directory is also where the files are sorted to.
        settings.SourceDirectory = destination;
        temp.CreateFile("destination", "Alpha", "Season 1", "Alpha.S01E01.avi");
        var results = await ScanAsync();
        results.Should().ContainSingle();

        await fileManager.MoveFileAsync(results, overwrite: true, cancellationToken: Token);

        File.ReadAllText(SortedEpisodeOne).Should().Be("content of Alpha.S01E01.avi");
        alpha.Episodes[0].FileCount.Should().Be(0, "nothing was sorted");
    }

    [Fact]
    public async Task AnEpisodeThatIsThereUnderAnotherNameIsRenamedInsteadOfSortedAgain()
    {
        settings.RenameIfExists = true;
        var existing = temp.CreateFile("destination", "Alpha", "Season 1", "alpha.s01e01.old.avi");
        var file = temp.CreateFile("source", "alpha.s01e01.avi");
        var results = await ScanAsync();

        await fileManager.MoveFileAsync(results, cancellationToken: Token);

        File.Exists(existing).Should().BeFalse();
        File.ReadAllText(SortedEpisodeOne).Should().Be("content of alpha.s01e01.old.avi");
        File.Exists(file).Should().BeTrue("the episode was there already, the new file is left alone");
        alpha.Episodes[0].FileCount.Should().Be(0, "no file was added");
    }

    [Fact]
    public async Task AFileWithAnOverwriteKeywordReplacesTheEpisodeThatIsThere()
    {
        var existing = temp.CreateFile("destination", "Alpha", "Season 1", "alpha.s01e01.old.avi");
        alpha.Episodes[0].FileCount = 1;
        temp.CreateFile("source", "alpha.s01e01.REPACK.avi");
        var results = await ScanAsync();

        await fileManager.MoveFileAsync(results, cancellationToken: Token);

        File.Exists(existing).Should().BeFalse("the repack replaces it");
        File.ReadAllText(SortedEpisodeOne).Should().Be("content of alpha.s01e01.REPACK.avi");
        alpha.Episodes[0].FileCount.Should().Be(1);
    }

    [Fact]
    public async Task AShowWithACustomDestinationIsSortedThere()
    {
        var custom = temp.CreateDirectory("custom");
        alpha.UseCustomDestination = true;
        alpha.CustomDestinationDir = custom;
        temp.CreateFile("source", "alpha.s01e01.avi");
        var results = await ScanAsync();

        await fileManager.MoveFileAsync(results, cancellationToken: Token);

        File.Exists(Path.Combine(custom, "Alpha", "Season 1", "Alpha.S01E01.avi")).Should().BeTrue();
        File.Exists(SortedEpisodeOne).Should().BeFalse();
    }

    [Fact]
    public async Task AShowWithACustomFormatIsNamedByIt()
    {
        alpha.UseCustomFormat = true;
        alpha.CustomFormat = "{SName(_)}_{SNum(1)}x{ENum(2)}_{EName(_)}{Ext}";
        temp.CreateFile("source", "alpha.s01e01.avi");
        var results = await ScanAsync();

        await fileManager.MoveFileAsync(results, cancellationToken: Token);

        File.Exists(Path.Combine(destination, "Alpha_1x01_One.avi")).Should().BeTrue();
    }

    [Fact]
    public async Task RefreshingTheFileCountsCountsTheFilesInTheDestinations()
    {
        temp.CreateFile("destination", "Alpha", "Season 1", "Alpha.S01E01.avi");
        temp.CreateFile("destination", "Alpha", "Season 1", "Alpha.S01E01.copy.avi");
        temp.CreateFile("destination", "Alpha", "Season 1", "Unknown.S01E01.avi");
        alpha.Episodes[1].FileCount = 4;

        await scanManager.RefreshFileCountsAsync(Token);

        alpha.Episodes[0].FileCount.Should().Be(2);
        alpha.Episodes[1].FileCount.Should().Be(0);
        await storageProvider.Received(1).SaveShowsAsync(
            Arg.Is<IEnumerable<TvShow>>(x => x.Single() == alpha), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ADestinationFolderIsSearchedWithoutLookingUpUnknownShows()
    {
        settings.AddUnmatchedShows = true;
        temp.CreateFile("destination", "Alpha.S01E01.avi");
        temp.CreateFile("destination", "Unknown.S01E01.avi");
        temp.CreateFile("destination", "Below", "Alpha.S01E02.avi");

        // What is below the folder is only searched when the scan of the source directory does that too.
        settings.RecurseSubdirectories = false;
        var results = await scanManager.SearchDestinationFolderAsync(new DirectoryInfoWrap(destination), Token);
        results.Select(x => x.InputFile.Name).Should().BeEquivalentTo("Alpha.S01E01.avi", "Unknown.S01E01.avi");

        settings.RecurseSubdirectories = true;
        results = await scanManager.SearchDestinationFolderAsync(new DirectoryInfoWrap(destination), Token);
        results.Should().HaveCount(3);
        results.Single(x => x.ShowName == "Unknown").Show.Should().BeNull();
        await dataProvider.DidNotReceiveWithAnyArgs().SearchShowAsync(default, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task TheFullPathOfAResultWithoutAnEpisodeCannotBeGiven()
    {
        temp.CreateFile("source", "alpha.s09e09.avi");
        var results = await ScanAsync();
        results.Should().ContainSingle().Which.Episode.Should().BeNull();

        var getFullPath = () => fileResultManager.GetFullPath(results[0], new DirectoryInfoWrap(destination));

        getFullPath.Should().Throw<InvalidOperationException>();
        fileResultManager.FormatOutputPath(results[0]).Should().BeEmpty();
        fileResultManager.FormatOutputPath(new FileResult()).Should().BeEmpty();
    }
}
