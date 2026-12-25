// --------------------------------------------------------------------------------------------------------------------
// <copyright company="TVSorter" file="ScanManagerTests.cs">
//   2025 - Andrew Jackson & Nicolas Pierre
// </copyright>
// <summary>
//   Tests for the  class.
// </summary>
// --------------------------------------------------------------------------------------------------------------------

using Microsoft.Extensions.Logging.Abstractions;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AwesomeAssertions;
using NSubstitute;
using TVSorter.Data;
using TVSorter.Files;
using TVSorter.Model;
using TVSorter.Repository;
using TVSorter.Wrappers;
using Xunit;

namespace TVSorter.Test;

/// <summary>
///     Tests for the <see cref="ScanManager" /> class.
/// </summary>
public class ScanManagerTests : ManagerTestBase
{
    /// <summary>
    ///     Sets up the tests in the fixture.
    /// </summary>
    public ScanManagerTests()
    {
        Setup();

        dataProvider = Substitute.For<IDataProvider>();
        tvShowRepository = new TvShowRepository(StorageProvider, dataProvider, NullLogger<TvShowRepository>.Instance);
        scanManager = new ScanManager(StorageProvider, tvShowRepository, NullLogger<ScanManager>.Instance);
    }

    /// <summary>
    ///     Gets or sets the data provider.
    /// </summary>
    private readonly IDataProvider dataProvider;

    /// <summary>
    ///     The scan manager that the tests will be performed on.
    /// </summary>
    private readonly ScanManager scanManager;

    /// <summary>
    ///     The TV show repository.
    /// </summary>
    private readonly ITvShowRepository tvShowRepository;

    /// <summary>
    /// This test will test several different output formats to ensure
    /// that the destination paths are correct.
    /// </summary>
    /// <param name="format">The format being tested.</param>
    /// <param name="expectedResult">The expected result.</param>
    [Theory]
    [InlineData(
        @"{FName}\Season {SNum(1)}\{SName(.)}.S{SNum(2)}E{ENum(2)}.{EName(.)}{Ext}",
        @"Alpha Folder\Season 1\Alpha.Show.S01E01.Episode.One.(1).avi")]
    [InlineData(
        @"{FName}\{Date(yyyy)}\{Date(MMM)}\{SName(.)}.S{SNum(2)}E{ENum(2)}.{Date(dd-MMM-yyyy)}.{EName(.)}{Ext}",
        @"Alpha Folder\2012\Jan\Alpha.Show.S01E01.01-Jan-2012.Episode.One.(1).avi")]
    [InlineData(@"{FName}", "Alpha Folder")]
    [InlineData(@"{SName( )} {SName(.)} {SName(_)}", "Alpha Show Alpha.Show Alpha_Show")]
    [InlineData(
        @"{EName( )} {EName(.)} {EName(_)}",
        "Episode One (1) Episode.One.(1) Episode_One_(1)")]
    [InlineData(@"{SNum(1)} {SNum(2)} {SNum(3)}",  "1 01 001")]
    [InlineData(@"{ENum(1)} {ENum(2)} {ENum(3)}", "1 01 001")]
    [InlineData(@"{Date(yyyy)} {Date(MM)} {Date(MMM)} {Date(dd)}",  "2012 01 Jan 01")]
    public void TestOutputFormat(string format, string expectedResult)
    {
        // Creat the result.
        var result = new FileResult
        {
            Checked = true,
            Show = TestShows.First(),
            InputFile = Substitute.For<IFileInfo>(),
        };
        result.Episode = result.Show.Episodes.First();
        result.Episodes = new List<Episode> { result.Episode };
        result.InputFile.Extension.Returns(".avi");

        var fileResultManager = new FileResultManager(StorageProvider);

        // Format the string.
        var fileResult = fileResultManager.FormatOutputPath(result, format);

        fileResult.Should().Be(expectedResult);
    }

    /// <summary>
    ///     Asserts the result matches the first show and its first episode.
    /// </summary>
    /// <param name="result">
    ///     The result to check.
    /// </param>
    private void MatchesShow1(FileResult result)
    {
        TestShows.First().Should().BeEquivalentTo(result.Show, "The result should be the first test show.");
        TestShows.First().Episodes.First().Should().BeEquivalentTo(result.Episode, "The result should match the show's first episode.");
    }

    /// <summary>
    ///     Tests that an alternate name is added to an existing show.
    /// </summary>
    [Fact]
    public async Task AddAlternateName()
    {
        var alpha = TestShows.First();

        // When the data provider is searched for ShowName, return Alpha.
        dataProvider.SearchShowAsync("ShowName", Arg.Any<CancellationToken>()).Returns(new List<TvShow> { alpha });

        // Create the file to be searched.
        CreateTestFile(Root, "ShowName.S01E01.avi");

        // When the show is saved, alpha should contain ShowName as an alternate name.
        StorageProvider.When(x => x.SaveShowAsync(alpha, Arg.Any<CancellationToken>()))
            .Do(x => Assert.Contains("ShowName", x.Arg<TvShow>().AlternateNames));

        var results = await scanManager.RefreshAsync(Root, cancellationToken: TestContext.Current.CancellationToken);

        // There should be one result matching Delta Episode 1.
        results.Should().HaveCount(1, "There should be one result.");
        results[0].Show.Should().BeEquivalentTo(alpha, "The show should be Alpha");

        // Check that the results were called.
        await StorageProvider.Received(1).SaveShowAsync(alpha, Arg.Any<CancellationToken>());
    }

    /// <summary>
    ///     Tests the functionality to add unmatched shows.
    /// </summary>
    /// <summary>
    ///     Makes the storage hold the given shows instead of the test shows.
    /// </summary>
    private void SetupShows(params TvShow[] shows)
        => StorageProvider.LoadTvShowsAsync(Arg.Any<CancellationToken>()).Returns(_ => shows.ToList());

    [Fact]
    public void ResettingTheShowOfAFileWithoutAnEpisodeNumberLeavesItWithoutEpisode()
    {
        var file = CreateTestFile(Root, "Alpha.Special.avi")[0];
        var alpha = TestShows.First();
        var result = new FileResult { InputFile = file, Episode = alpha.Episodes[0] };

        scanManager.ResetShow(result, alpha);

        result.Show.Should().BeSameAs(alpha);
        result.Episode.Should().BeNull();
    }

    /// <summary>
    ///     An expression has to give a season and an episode, or a year, a month and a day.
    /// </summary>
    [Theory]
    [InlineData(@"special", "Alpha.Show.special.avi")]
    [InlineData(@"s(?<S>\d+)", "Alpha.Show.s01.avi")]
    [InlineData(@"(?<Y>\d{4})", "Alpha.Show.2012.avi")]
    [InlineData(@"(?<Y>\d{4})\.(?<M>\d\d)", "Alpha.Show.2012.01.avi")]
    public async Task AnExpressionThatGivesNoEpisodeOrDateIsRefused(string expression, string fileName)
    {
        StorageProvider.Settings.RegularExpressions = [expression];
        CreateTestFile(Root, fileName);

        var refresh = () => scanManager.RefreshAsync(Root, TestContext.Current.CancellationToken);

        (await refresh.Should().ThrowAsync<Exception>()).WithMessage("Invalid regular expression.");
    }

    [Fact]
    public async Task ADirectoryThatCannotBeReadFailsTheScan()
    {
        StorageProvider.Settings.RecurseSubdirectories = true;
        CreateTestFile(Root, "Alpha.S01E01.avi");
        Root.GetDirectories().Returns(_ => throw new UnauthorizedAccessException("No access"));

        var refresh = () => scanManager.RefreshAsync(Root, TestContext.Current.CancellationToken);

        // Counting the subdirectories for the progress must not hide the error, the scan gives it.
        (await refresh.Should().ThrowAsync<UnauthorizedAccessException>()).WithMessage("No access");
    }

    [Fact]
    public async Task OfSeveralSearchResultsOnlyAnExactNameIsAdded()
    {
        TvShow Found(int id, string name) => new() { Name = name, FolderName = name, TvdbId = id };
        dataProvider.SearchShowAsync("Gamma", Arg.Any<CancellationToken>())
            .Returns(new List<TvShow> { Found(3, "gamma"), Found(4, "Gamma Two") });
        dataProvider.SearchShowAsync("Delta", Arg.Any<CancellationToken>())
            .Returns(new List<TvShow> { Found(5, "Delta Force"), Found(6, "Delta Two") });
        dataProvider.When(x => x.UpdateShowAsync(Arg.Any<TvShow>(), Arg.Any<CancellationToken>()))
            .Do(x => x.Arg<TvShow>().Episodes = [new Episode { TvdbId = "31", SeasonNumber = 1, EpisodeNumber = 1 }]);
        CreateTestFile(Root, "Gamma.S01E01.avi", "Delta.S01E01.avi");

        var results = await scanManager.RefreshAsync(Root, TestContext.Current.CancellationToken);

        var gamma = results.Single(x => x.ShowName == "Gamma");
        gamma.Show.TvdbId.Should().Be(3);
        gamma.Episode.TvdbId.Should().Be("31");
        results.Single(x => x.ShowName == "Delta").Show.Should().BeNull("none of the results has that name");
        await StorageProvider.Received().SaveShowAsync(Arg.Is<TvShow>(x => x.TvdbId == 3), Arg.Any<CancellationToken>());
        await StorageProvider.DidNotReceive().SaveShowAsync(Arg.Is<TvShow>(x => x.TvdbId != 3), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AShowThatIsNotFoundIsSearchedOnce()
    {
        dataProvider.SearchShowAsync("Nope", Arg.Any<CancellationToken>()).Returns(new List<TvShow>());
        CreateTestFile(Root, "Nope.S01E01.avi", "Nope.S01E02.avi");

        var results = await scanManager.RefreshAsync(Root, TestContext.Current.CancellationToken);

        results.Should().HaveCount(2);
        results.Should().OnlyContain(x => x.Incomplete && x.ShowName == "Nope");
        await dataProvider.Received(1).SearchShowAsync("Nope", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AFileNameWithoutAShowNameHasNoShow()
    {
        CreateTestFile(Root, "S01E01.avi");

        var results = await scanManager.RefreshAsync(Root, TestContext.Current.CancellationToken);

        results.Should().ContainSingle();
        results[0].Show.Should().BeNull();
        results[0].ShowName.Should().BeEmpty();
        await dataProvider.DidNotReceiveWithAnyArgs().SearchShowAsync(default, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task ALockedShowThatIsMatchedIsUnlockedAndUpdatedOnce()
    {
        var alpha = TestShows.First();
        alpha.Locked = true;
        SetupShows(alpha);
        StorageProvider.Settings.UnlockMatchedShows = true;
        CreateTestFile(Root, "Alpha.S01E01.avi", "Alpha.S01E02.avi");

        var results = await scanManager.RefreshAsync(Root, TestContext.Current.CancellationToken);

        results.Should().HaveCount(2);
        alpha.Locked.Should().BeFalse();
        await dataProvider.Received(1).UpdateShowAsync(alpha, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ALockedShowStaysLockedWithoutTheSetting()
    {
        var alpha = TestShows.First();
        alpha.Locked = true;
        SetupShows(alpha);
        CreateTestFile(Root, "Alpha.S01E01.avi");

        await scanManager.RefreshAsync(Root, TestContext.Current.CancellationToken);

        alpha.Locked.Should().BeTrue();
        await dataProvider.DidNotReceiveWithAnyArgs().UpdateShowAsync(default, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task AShowThatWasNotUpdatedForDaysIsUpdatedWhenItIsMatched()
    {
        var alpha = TestShows.First();
        alpha.LastUpdated = DateTime.Now.AddDays(-6);
        SetupShows(alpha);
        CreateTestFile(Root, "Alpha.S01E01.avi");

        await scanManager.RefreshAsync(Root, TestContext.Current.CancellationToken);

        await dataProvider.Received(1).UpdateShowAsync(alpha, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ShowsThatAreAddedChangedOrRemovedAreKnownToTheNextScan()
    {
        StorageProvider.Settings.AddUnmatchedShows = false;
        var gamma = new TvShow
        {
            Name = "Gamma",
            FolderName = "Gamma",
            TvdbId = 3,
            LastUpdated = DateTime.Now,
            Episodes = [new Episode { TvdbId = "311", SeasonNumber = 1, EpisodeNumber = 1 }],
        };
        CreateTestFile(Root, "Gamma.S01E01.avi", "Renamed.S01E01.avi");

        // Before the first scan there are no shows to keep up to date yet.
        StorageProvider.TvShowAdded += Raise.EventWith(new TvShowEventArgs(gamma));
        StorageProvider.TvShowChanged += Raise.EventWith(new TvShowEventArgs(gamma));
        StorageProvider.TvShowRemoved += Raise.EventWith(new TvShowEventArgs(gamma));
        var results = await scanManager.RefreshAsync(Root, TestContext.Current.CancellationToken);
        results.Should().OnlyContain(x => x.Show == null);

        StorageProvider.TvShowAdded += Raise.EventWith(new TvShowEventArgs(gamma));
        results = await scanManager.RefreshAsync(Root, TestContext.Current.CancellationToken);
        results.Single(x => x.ShowName == "Gamma").Show.Should().BeSameAs(gamma);
        results.Single(x => x.ShowName == "Renamed").Show.Should().BeNull();

        // The same show, saved with another name.
        var renamed = new TvShow { Name = "Renamed", FolderName = "Renamed", TvdbId = 3, LastUpdated = DateTime.Now, Episodes = gamma.Episodes };
        StorageProvider.TvShowChanged += Raise.EventWith(new TvShowEventArgs(renamed));
        results = await scanManager.RefreshAsync(Root, TestContext.Current.CancellationToken);
        results.Single(x => x.ShowName == "Renamed").Show.Should().BeSameAs(renamed);
        results.Single(x => x.ShowName == "Gamma").Show.Should().BeNull();

        StorageProvider.TvShowRemoved += Raise.EventWith(new TvShowEventArgs(renamed));
        results = await scanManager.RefreshAsync(Root, TestContext.Current.CancellationToken);
        results.Should().OnlyContain(x => x.Show == null);

        // Removing a show that is not known changes nothing, a change of one makes it known.
        StorageProvider.TvShowRemoved += Raise.EventWith(new TvShowEventArgs(renamed));
        StorageProvider.TvShowChanged += Raise.EventWith(new TvShowEventArgs(gamma));
        results = await scanManager.RefreshAsync(Root, TestContext.Current.CancellationToken);
        results.Single(x => x.ShowName == "Gamma").Show.Should().BeSameAs(gamma);
        results.Single(x => x.ShowName == "Renamed").Show.Should().BeNull();
    }

    [Fact]
    public async Task AddUnmatchedShow()
    {
        // Create new show and episodes
        var delta = new TvShow { Name = "Delta", FolderName = "Delta", TvdbId = 4 };
        var episode1 = new Episode { EpisodeNumber = 1, SeasonNumber = 1, Name = "Episode 1", TvdbId = "41" };

        // Create a file for the search to return.
        CreateTestFile(Root, "Delta.S01E01.avi");

        // When the data provider searches for Delta return the delta show.
        dataProvider.SearchShowAsync("Delta", Arg.Any<CancellationToken>()).Returns(new List<TvShow> { delta });

        // When the show is saved, get the new show. A new one will be created by
        // TvShow.FromSearchResult
        StorageProvider.When(x => x.SaveShowAsync(Arg.Any<TvShow>(), Arg.Any<CancellationToken>())).Do(x => { delta = x.Arg<TvShow>(); });

        // Delta should be updated.When it is, add the episode.
        dataProvider.When(x => x.UpdateShowAsync(delta, Arg.Any<CancellationToken>())).Do(x => { delta.Episodes = [episode1]; });

        // Search the folder.
        var results = await scanManager.RefreshAsync(Root, cancellationToken: TestContext.Current.CancellationToken);

        // There should be one result matching Delta Episode 1.
        results.Should().HaveCount(1, "There should be one result.");
        results[0].Show.Should().BeEquivalentTo(delta, "The show should be Delta");
        results[0].Episode.Should().BeEquivalentTo(episode1, "The episode should be Episode 1");
    }

    /// <summary>
    ///     Tests the output format the dual episodes.
    /// </summary>
    [Fact]
    public void DualEpisodeFormatting()
    {
        // Creat the result.
        var result = new FileResult
        {
            Checked = true,
            Show = TestShows.First(),
            InputFile = Substitute.For<IFileInfo>(),
        };
        result.Episode = result.Show.Episodes.First();
        result.Episodes = new List<Episode> { result.Episode, result.Show.Episodes[1] };
        result.InputFile.Extension.Returns(".avi");

        var fileResultManager = new FileResultManager(StorageProvider);

        // Format the string.
        var output = fileResultManager.FormatOutputPath(result, "{SName(.)}.S{SNum(2)}E{ENum(2)}.{EName(.)}");
        "Alpha.Show.S01E01-02.Episode.One.(1-2)".Should().BeEquivalentTo(output, "The output format does not match what it should be.");
    }

    /// <summary>
    ///     Tests the scanner ability to detect dual episodes.
    /// </summary>
    [Fact]
    public async Task DualEpisodeScanning()
    {
        CreateTestFile(Root, "Alpha.S01E01-02.avi");

        var results = await scanManager.RefreshAsync(Root, cancellationToken: TestContext.Current.CancellationToken);

        results.Should().HaveCount(1, "There should be one result.");
        MatchesShow1(results[0]);
        results[0].Episodes.Count.Should().Be(2, "There should be 2 episode in the result.");
        TestShows.First().Episodes[1].Should().BeEquivalentTo(results[0].Episodes[1], "The second episode should be show's second episode.");
    }

    /// <summary>
    ///     Tests the precedence of the the regular expressions to ensure that the higher listed match is used in the case of
    ///     multiple matches.
    /// </summary>
    /// <param name="seasonEpisodeNumber">
    ///     The season and episode number string format.
    /// </param>
    [Theory]
    [InlineData("S01E01.2x2")]
    [InlineData("S1E1.2012-02-02")]
    [InlineData("1 - 1.2x2")]
    [InlineData("1x1.0202")]
    [InlineData("01x01.0202")]
    [InlineData("0101.s2.e2")]
    [InlineData("s1.e1.s2.e2")]
    [InlineData("2012.01.01.Feb.02.2012")]
    [InlineData("Jan.01.2012.2x2")]
    public async Task EpisodeFormatPrecedence(string seasonEpisodeNumber)
    {
        CreateTestFile(Root, "Alpha." + seasonEpisodeNumber + ".avi");

        var results = await scanManager.RefreshAsync(Root, cancellationToken: TestContext.Current.CancellationToken);

        results.Should().HaveCount(1, "There should be one result.");
        MatchesShow1(results[0]);
    }

    /// <summary>
    ///     Tests that the system is able to match to the correct show. Allows for variations on the name and alternate names.
    /// </summary>
    /// <param name="showName">
    ///     The show's name in the file name.
    /// </param>
    [Theory]
    [InlineData("Alpha")]
    [InlineData("Alpha.Folder")]
    [InlineData("ALPHA_FOLDER")]
    [InlineData("ALPHA-FOLDER")]
    [InlineData("Alt Name")]
    [InlineData("AlT.Name")]
    [InlineData("Alt_Name")]
    [InlineData("alt-name")]
    [InlineData("Alpha Show")]
    [InlineData("Alpha.Show")]
    [InlineData("Alpha_Show")]
    [InlineData("Alpha-Show")]
    public async Task MatchesShow(string showName)
    {
        CreateTestFile(Root, showName + ".S01E01.avi");

        var results = await scanManager.RefreshAsync(Root, cancellationToken: TestContext.Current.CancellationToken);

        results.Should().HaveCount(1, "There should be one result.");
        MatchesShow1(results[0]);
    }

    /// <summary>
    ///     Tests that the program doesn't return matches for files that don't have a season/episode number or date in them.
    /// </summary>
    [Fact]
    public async Task NotAnEpisode()
    {
        CreateTestFile(Root, "Alpha.avi");
        CreateTestFile(Root, "Alpha.S01E01.noext");

        var results = await scanManager.RefreshAsync(Root, cancellationToken: TestContext.Current.CancellationToken);

        results.Should().HaveCount(0, "There should be one result.");
    }

    /// <summary>
    ///     Tests the scanner is not scanning recursively when it shouldn't be.
    /// </summary>
    [Fact]
    public async Task NotRecursiveScanning()
    {
        var sub = CreateTestDirectory(Root, "Sub");
        CreateTestFile(sub[0], "Alpha.S01E01.avi");
        var results = await scanManager.RefreshAsync(Root, cancellationToken: TestContext.Current.CancellationToken);
        results.Should().HaveCount(0, "There should be one result.");
    }

    /// <summary>
    ///     Tests that the scanner works recursively.
    /// </summary>
    [Fact]
    public async Task RecursiveScanner()
    {
        var sub = CreateTestDirectory(Root, "Sub");
        CreateTestFile(sub[0], "Alpha.S01E01.avi");

        StorageProvider.Settings.RecurseSubdirectories = true;

        var results = await scanManager.RefreshAsync(Root, cancellationToken: TestContext.Current.CancellationToken);
        results.Should().HaveCount(1, "There should be one result.");
        MatchesShow1(results[0]);
    }

    /// <summary>
    ///     Tests the refresh file counts function.
    /// </summary>
    [Fact]
    public async Task RefreshFileCountsTest()
    {
        // Create the folder and files to test.
        var folders = CreateTestDirectory(Root, "Alpha Folder", "Beta Folder");
        CreateTestFile(folders[0], "Alpha.S01E01.avi", "Alpha.S01E01.Name.avi", "Alpha.S01E01-02.avi");
        TestShows.First(x => x.Name == "Beta Show").Episodes[0].FileCount = 1;

        // When save shows is called. Assert that each episode has the correct file count.
        await StorageProvider.SaveShowsAsync(
            Arg.Do(
                new Action<IEnumerable<TvShow>>(
                    x =>
                    {
                        var shows = x.ToList();
                        shows[0].Episodes[0].FileCount.Should().Be(3);
                        shows[0].Episodes[1].FileCount.Should().Be(1);
                        shows[1].Episodes[0].FileCount.Should().Be(0);
                    })),
            Arg.Any<CancellationToken>());

        // Refresh the file counts.
        await scanManager.RefreshFileCountsAsync(new[] { Root }, cancellationToken: TestContext.Current.CancellationToken);

        // Ensure that the call was made. If it was the delegate above will not have been run.
        await StorageProvider.Received(1).SaveShowsAsync(Arg.Any<IEnumerable<TvShow>>(), Arg.Any<CancellationToken>());
    }

    /// <summary>
    ///     Tests the Refresh method can find a show with lots of different formats.
    /// </summary>
    /// <param name="seasonEpisodeNumber">
    ///     The season and episode number string format.
    /// </param>
    [Theory]
    [InlineData("S01E01")]
    [InlineData("S1E1")]
    [InlineData("1 - 1")]
    [InlineData("1x1")]
    [InlineData("01x01")]
    [InlineData("0101")]
    [InlineData("s1.e1")]
    [InlineData("2012.01.01")]
    [InlineData("Jan.01.2012")]
    public async Task RefreshFindShow(string seasonEpisodeNumber)
    {
        CreateTestFile(Root, "Alpha." + seasonEpisodeNumber + ".avi");

        var results = await scanManager.RefreshAsync(Root, cancellationToken: TestContext.Current.CancellationToken);

        results.Should().HaveCount(1, "There should be one result.");
        MatchesShow1(results[0]);
    }

    /// <summary>
    ///     Tests the functionality to reset the show on a result. The show should rematch the episode to an episode in the new
    ///     show.
    /// </summary>
    [Fact]
    public async Task ResetShow()
    {
        CreateTestFile(Root, "Alpha.S01E01.avi");

        var results = await scanManager.RefreshAsync(Root, cancellationToken: TestContext.Current.CancellationToken);

        results.Should().HaveCount(1, "There should be one result.");
        MatchesShow1(results[0]);

        scanManager.ResetShow(results[0], TestShows.First(x => x.Name == "Beta Show"));
        "Beta Show".Should().BeEquivalentTo(results[0].Show.Name, "The show hasn't changed.");
        "211".Should().BeEquivalentTo(results[0].Episode.TvdbId, "The episode hasn't changed.");
    }

    /// <summary>
    ///     Tests the functionality to reset the show. In this case, the destination show doesn't have the same episode.
    /// </summary>
    [Fact]
    public async Task ResetShowNoEpisode()
    {
        CreateTestFile(Root, "Alpha.S02E02.avi");

        var results = await scanManager.RefreshAsync(Root, cancellationToken: TestContext.Current.CancellationToken);

        results.Should().HaveCount(1, "There should be one result.");
        scanManager.ResetShow(results[0], TestShows.First(x => x.Name == "Beta Show"));
        "Beta Show".Should().BeEquivalentTo(results[0].Show.Name, "The show hasn't changed.");
        results[0].Episode.Should().BeNull("The episode shouldn't have been matched.");
    }

    /// <summary>
    ///     Tests the functionality to reset the show. In this case, the destination show doesn't have the same episode.
    /// </summary>
    [Fact]
    public async Task ResetShowToNull()
    {
        CreateTestFile(Root, "Alpha.S02E02.avi");

        var results = await scanManager.RefreshAsync(Root, cancellationToken: TestContext.Current.CancellationToken);

        results.Should().HaveCount(1, "There should be one result.");
        scanManager.ResetShow(results[0], null);
        results[0].Show.Should().BeNull("The show hasn't changed.");
        results[0].Episode.Should().BeNull("The episode shouldn't have been matched.");
    }

    /// <summary>
    ///     Tests the search new shows function.
    /// </summary>
    [Fact]
    public async Task SearchShowTest()
    {
        var gamma = new TvShow { Name = "Gamma", TvdbId = 3, FolderName = "Gamma Folder" };
        var delta = new TvShow { Name = "Delta", TvdbId = 4, FolderName = "Delta Folder" };
        var delta2 = new TvShow { Name = "Delta2", TvdbId = 5, FolderName = "Delta2 Folder" };

        dataProvider.SearchShowAsync("Gamma Folder", Arg.Any<CancellationToken>()).Returns(new List<TvShow> { gamma });
        dataProvider.SearchShowAsync("Delta Folder", Arg.Any<CancellationToken>()).Returns(new List<TvShow> { delta, delta2 });

        // Create the directories that will be searched.
        CreateTestDirectory(Root, "Alpha Folder", "Beta Folder", "Gamma Folder", "Delta Folder");

        var results = await scanManager.SearchNewShowsAsync(new[] { Root }, cancellationToken: TestContext.Current.CancellationToken);

        // Assert that dataProvider.SearchShow was not called for Alpha and Beta since they already exist in storage.
        await dataProvider.DidNotReceive().SearchShowAsync("Alpha Folder", Arg.Any<CancellationToken>());
        await dataProvider.DidNotReceive().SearchShowAsync("Beta Folder", Arg.Any<CancellationToken>());

        // Assert that other shows where only searched once.
        await dataProvider.Received(1).SearchShowAsync("Gamma Folder", Arg.Any<CancellationToken>());
        await dataProvider.Received(1).SearchShowAsync("Delta Folder", Arg.Any<CancellationToken>());

        // Ensure that there were only 2 calls in total.
        await dataProvider.ReceivedWithAnyArgs(2).SearchShowAsync(default, TestContext.Current.CancellationToken);

        // Ensure that the Gamma show was saved as there was only one result.
        await StorageProvider.Received(1).SaveShowAsync(gamma, Arg.Any<CancellationToken>());

        // Should only have the Delta show in the results.
        results.Count.Should().Be(1);
        results["Delta Folder"].Count.Should().Be(2);

        // Check that the results are the shows that the data provider returned.
        results["Delta Folder"][0].Should().Be(delta);
        results["Delta Folder"][1].Should().Be(delta2);
    }
}
