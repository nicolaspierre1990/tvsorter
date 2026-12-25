using System;
using System.Linq;
using AwesomeAssertions;
using NSubstitute;
using TVSorter.Files;
using TVSorter.Model;
using TVSorter.Storage;
using TVSorter.Wrappers;
using Xunit;

namespace TVSorter.Test;

/// <summary>
///     Tests the format codes of the output path.
/// </summary>
public class FileResultManagerTests
{
    private readonly FileResultManager manager = new(Substitute.For<IStorageProvider>());

    /// <summary>
    ///     A result of the show "Mr. Smith - Day 1" with an episode for each of the names, numbered from 1 in season 2.
    /// </summary>
    private static FileResult CreateResult(params string[] episodeNames)
    {
        var file = Substitute.For<IFileInfo>();
        file.Extension.Returns(".avi");
        var episodes = episodeNames
            .Select((name, index) => new Episode
            {
                Name = name,
                SeasonNumber = 2,
                EpisodeNumber = index + 1,
                FirstAir = new DateTime(2012, 3, 4),
            })
            .ToList();

        return new FileResult
        {
            InputFile = file,
            Show = new TvShow { Name = "Mr. Smith - Day 1", FolderName = "Smith" },
            Episode = episodes.FirstOrDefault() ?? new Episode { Name = "None" },
            Episodes = episodes,
        };
    }

    [Theory]
    [InlineData("{FName}{Ext}", "Smith.avi")]
    [InlineData("{ENum(2)}", "01")]
    [InlineData("{ENum(0)}", "1")]
    [InlineData("{SNum(3)}", "002")]
    [InlineData("{EName(_)}", "The_Pilot")]
    [InlineData("{Date(yyyy-MM-dd)}", "2012-03-04")]
    // A separator is not doubled and not put around a dash.
    [InlineData("{SName(.)}", "Mr.Smith-Day.1")]
    // A time has colons, which a file name can't have.
    [InlineData("{Date(HH:mm)}", "00.00")]
    public void AFormatCodeIsReplaced(string format, string expected)
    {
        manager.FormatOutputPath(CreateResult("The Pilot"), format).Should().Be(expected);
    }

    /// <summary>
    ///     A code that is not known or has an argument that it can't use is left as it was written.
    /// </summary>
    [Theory]
    [InlineData("{ENum(two)}")]
    [InlineData("{SNum(two)}")]
    [InlineData("{Date(q)}")]
    [InlineData("{Unknown(1)}")]
    public void ACodeThatCannotBeUsedIsLeft(string format)
    {
        manager.FormatOutputPath(CreateResult("The Pilot"), format).Should().Be(format);
    }

    [Fact]
    public void WithoutEpisodesTheNumbersAreLeft()
    {
        manager.FormatOutputPath(CreateResult(), "{SNum(2)}x{ENum(2)}").Should().Be("{SNum(2)}x{ENum(2)}");
    }

    [Theory]
    // Parts of one episode: the name once, with the part numbers.
    [InlineData("Pilot (1)", "Pilot (2)", "Pilot (1-2)")]
    // Numbered, but not the same episode.
    [InlineData("First (1)", "Second (2)", "First (1)-Second (2)")]
    [InlineData("First", "Second", "First-Second")]
    [InlineData("First (1)", "Second", "First (1)-Second")]
    public void AFileWithSeveralEpisodesIsNamedAfterAllOfThem(string first, string second, string expected)
    {
        var result = CreateResult(first, second);

        manager.FormatOutputPath(result, "{EName( )}").Should().Be(expected);
        manager.FormatOutputPath(result, "{ENum(2)}").Should().Be("01-02");
        manager.FormatOutputPath(result, "{SNum(1)}").Should().Be("2", "both are of the same season");
    }
}
