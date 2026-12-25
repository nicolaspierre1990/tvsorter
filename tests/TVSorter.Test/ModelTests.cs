using System.Collections.Generic;
using System.IO;
using AwesomeAssertions;
using NSubstitute;
using TVSorter.Model;
using TVSorter.Wrappers;
using Xunit;

namespace TVSorter.Test;

public class ModelTests
{
    [Fact]
    public void ShowsAreEqualByTheirTvdbId()
    {
        var show = new TvShow { TvdbId = 1, Name = "Alpha" };
        var same = new TvShow { TvdbId = 1, Name = "Another name" };
        var other = new TvShow { TvdbId = 2, Name = "Alpha" };

        show.Equals(same).Should().BeTrue();
        show.Equals(other).Should().BeFalse();
        show.Equals((TvShow)null).Should().BeFalse();
        show.Equals((object)same).Should().BeTrue();
        show.Equals((object)show).Should().BeTrue();
        show.Equals((object)null).Should().BeFalse();
        show.Equals("Alpha").Should().BeFalse();
        show.GetHashCode().Should().Be(same.GetHashCode());
    }

    [Fact]
    public void EpisodesAreEqualByTheirTvdbId()
    {
        var episode = new Episode { TvdbId = "11", Name = "One" };
        var same = new Episode { TvdbId = "11", Name = "Another name" };
        var other = new Episode { TvdbId = "12", Name = "One" };

        episode.Equals(same).Should().BeTrue();
        episode.Equals(other).Should().BeFalse();
        episode.Equals((Episode)null).Should().BeFalse();
        episode.Equals((object)same).Should().BeTrue();
        episode.Equals((object)episode).Should().BeTrue();
        episode.Equals((object)null).Should().BeFalse();
        episode.Equals("11").Should().BeFalse();
        episode.GetHashCode().Should().Be(same.GetHashCode());
        new Episode().GetHashCode().Should().Be(0);
    }

    [Fact]
    public void AShowTellsWhichPropertyChanged()
    {
        var show = new TvShow { Name = "Alpha" };
        var changed = new List<string>();
        show.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        show.Name = "Alpha";
        show.Name = "Beta";
        show.Locked = true;
        show.UseDvdOrder = true;
        show.Banner = "banner.jpg";
        show.CustomFormat = "{FName}";
        show.Year = "2020";
        show.Overview = "About";

        // Setting the value it already has is not a change.
        changed.Should().Equal(
            nameof(TvShow.Name),
            nameof(TvShow.Locked),
            nameof(TvShow.UseDvdOrder),
            nameof(TvShow.Banner),
            nameof(TvShow.CustomFormat),
            nameof(TvShow.Year),
            nameof(TvShow.Overview));
        show.Locked.Should().BeTrue();
        show.UseDvdOrder.Should().BeTrue();
        show.Banner.Should().Be("banner.jpg");
        show.CustomFormat.Should().Be("{FName}");
        show.Year.Should().Be("2020");
        show.Overview.Should().Be("About");
    }

    [Fact]
    public void TheSettingsTellWhichPropertyChanged()
    {
        var settings = new Settings();
        var changed = new List<string>();
        settings.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        settings.SourceDirectory = "Source";
        settings.RecurseSubdirectories = true;
        settings.FileExtensions = [".avi"];

        changed.Should().Equal(
            nameof(Settings.SourceDirectory),
            nameof(Settings.RecurseSubdirectories),
            nameof(Settings.FileExtensions));
    }

    [Fact]
    public void ProgressIsDeterminateWhenTheTotalIsKnown()
    {
        new TaskProgressEventArgs(1, 4, "item").IsDeterminate.Should().BeTrue();
        new TaskProgressEventArgs(0, 0, null).IsDeterminate.Should().BeFalse();
    }

    [Fact]
    public void AFileSafeNameHasNoCharactersThatAFileNameCannotHave()
    {
        "What: a \"show\"?".GetFileSafeName().Should().Be("What a show");

        var ofNull = () => ((string)null).GetFileSafeName();
        ofNull.Should().Throw<System.ArgumentNullException>();
    }

    [Fact]
    public void AShowIsKnownByItsNameItsFolderAndItsAlternateNames()
    {
        var show = new TvShow { Name = "Alpha: Show", FolderName = "Alpha Folder", AlternateNames = ["alt.name"] };

        show.GetShowNames().Should().Contain(["Alpha: Show", "Alpha Folder", "alt.name", "alt name", "Alpha Show"]);

        // Without alternate names.
        new TvShow { Name = "Beta" }.GetShowNames().Should().Contain("Beta");
    }

    [Fact]
    public void TheCustomDestinationOfAShowIsItsDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), "Custom");
        var show = new TvShow { CustomDestinationDir = path };

        show.GetCustomDestinationDirectory().FullName.Should().Be(path);
    }

    [Fact]
    public void AResultIsIncompleteWithoutAShowOrAnEpisode()
    {
        new FileResult().Incomplete.Should().BeTrue();
        new FileResult { Show = new TvShow() }.Incomplete.Should().BeTrue();
        new FileResult { Episode = new Episode() }.Incomplete.Should().BeTrue();
        new FileResult { Show = new TvShow(), Episode = new Episode() }.Incomplete.Should().BeFalse();
    }

    [Fact]
    public void TheExampleResultIsComplete()
    {
        var example = FileResult.Example;

        example.Incomplete.Should().BeFalse();
        example.Show.Name.Should().Be("Show Name");
        example.Episodes.Should().Equal(example.Episode);
        example.InputFile.Extension.Should().Be(".avi");
    }

    [Fact]
    public void AResultContainsAKeywordWhateverTheCase()
    {
        var file = Substitute.For<IFileInfo>();
        file.Name.Returns("Alpha.S01E01.REPACK.avi");
        var result = new FileResult { InputFile = file };

        result.ContainsKeyword(["proper", "repack"]).Should().BeTrue();
        result.ContainsKeyword(["proper"]).Should().BeFalse();
        result.ContainsKeyword([]).Should().BeFalse();
    }
}
