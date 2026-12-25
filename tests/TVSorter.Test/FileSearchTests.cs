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
using Xunit;

namespace TVSorter.Test;

public class FileSearchTests
{
    private readonly IScanManager scanManager = Substitute.For<IScanManager>();

    private readonly IFileManager fileManager = Substitute.For<IFileManager>();

    private readonly FileSearch fileSearch;

    private readonly TvShow show = new()
    {
        TvdbId = 1,
        Name = "Alpha",
        Episodes =
        [
            new Episode { TvdbId = "11", SeasonNumber = 1, EpisodeNumber = 1 },
            new Episode { TvdbId = "12", SeasonNumber = 1, EpisodeNumber = 2 },
        ],
    };

    public FileSearchTests() => fileSearch = new FileSearch(scanManager, fileManager, NullLogger<FileSearch>.Instance);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <summary>
    ///     Makes a scan find a checked result with a show, a checked one without and an unchecked one.
    /// </summary>
    private async Task<List<FileResult>> SearchAsync()
    {
        var results = new List<FileResult>
        {
            new() { Checked = true, Show = show },
            new() { Checked = true },
            new() { Checked = false, Show = show },
        };
        scanManager.RefreshAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(results);
        await fileSearch.SearchAsync("sub", Token);
        return results;
    }

    [Fact]
    public async Task SearchKeepsTheResultsOfTheScan()
    {
        fileSearch.Results.Should().BeEmpty();

        var results = await SearchAsync();

        fileSearch.Results.Should().BeSameAs(results);
        await scanManager.Received(1).RefreshAsync("sub", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SearchWithoutASubdirectoryScansTheSourceDirectory()
    {
        scanManager.RefreshAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns([]);

        await fileSearch.SearchAsync(null, Token);

        await scanManager.Received(1).RefreshAsync(Path.DirectorySeparatorChar.ToString(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task MoveAndCopySortTheCheckedResults()
    {
        var results = await SearchAsync();
        var checkedResults = results.Where(x => x.Checked).ToList();

        await fileSearch.MoveAsync(Token);
        await fileSearch.CopyAsync(Token);

        await fileManager.Received(1).MoveFileAsync(
            Arg.Is<IEnumerable<FileResult>>(x => x.SequenceEqual(checkedResults)), false, Arg.Any<CancellationToken>());
        await fileManager.Received(1).CopyFileAsync(
            Arg.Is<IEnumerable<FileResult>>(x => x.SequenceEqual(checkedResults)), false, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SetEpisodeChangesTheCheckedResultsThatHaveAShow()
    {
        var results = await SearchAsync();

        fileSearch.SetEpisode(1, 2);

        results[0].Episode.Should().BeSameAs(show.Episodes[1]);
        results[0].Episodes.Should().Equal(show.Episodes[1]);
        results[1].Episode.Should().BeNull("it has no show");
        results[2].Episode.Should().BeNull("it is not checked");

        // An episode that the show doesn't have.
        fileSearch.SetEpisode(9, 9);
        results[0].Episode.Should().BeNull();
    }

    [Fact]
    public async Task SetShowResetsTheCheckedResults()
    {
        var results = await SearchAsync();
        var other = new TvShow { TvdbId = 2, Name = "Beta" };

        fileSearch.SetShow(other);

        scanManager.Received(1).ResetShow(results[0], other);
        scanManager.Received(1).ResetShow(results[1], other);
        scanManager.DidNotReceive().ResetShow(results[2], Arg.Any<TvShow>());
    }

    [Fact]
    public async Task RefreshFileCountsIsDoneByTheScanManager()
    {
        await fileSearch.RefreshFileCountsAsync(Token);

        await scanManager.Received(1).RefreshFileCountsAsync(Arg.Any<CancellationToken>());
    }
}
