using System;
using System.IO;
using System.Linq;
using AwesomeAssertions;
using TVSorter.Wrappers;
using Xunit;

namespace TVSorter.Test;

/// <summary>
///     Tests the wrappers around the file system, on real files.
/// </summary>
public sealed class WrapperTests : IDisposable
{
    private readonly TempDirectory temp = new();

    public void Dispose() => temp.Dispose();

    [Fact]
    public void AFileWrapDescribesItsFile()
    {
        var path = temp.CreateFile("sub", "episode.avi");

        var file = new FileInfoWrap(path);

        file.Exists.Should().BeTrue();
        file.Name.Should().Be("episode.avi");
        file.Extension.Should().Be(".avi");
        file.FullName.Should().Be(path);
        file.DirectoryName.Should().Be(temp.Combine("sub"));
        file.Directory.FullName.Should().Be(temp.Combine("sub"));
        file.ToString().Should().Be(path);
        new FileInfoWrap(temp.Combine("missing.avi")).Exists.Should().BeFalse();
    }

    [Fact]
    public void AFileCanBeCopiedMovedAndDeleted()
    {
        var file = new FileInfoWrap(new FileInfo(temp.CreateFile("episode.avi")));

        var copy = file.CopyTo(temp.Combine("copy.avi"));
        copy.Exists.Should().BeTrue();
        File.Exists(temp.Combine("episode.avi")).Should().BeTrue();

        file.MoveTo(temp.Combine("moved.avi"));
        File.Exists(temp.Combine("episode.avi")).Should().BeFalse();
        File.ReadAllText(temp.Combine("moved.avi")).Should().Be("content of episode.avi");

        copy.Delete();
        File.Exists(temp.Combine("copy.avi")).Should().BeFalse();
    }

    [Fact]
    public void ADirectoryWrapListsWhatIsInIt()
    {
        temp.CreateFile("one.avi");
        temp.CreateFile("two.mkv");
        temp.CreateFile("Show", "three.avi");
        temp.CreateDirectory("Empty");

        var directory = new DirectoryInfoWrap(temp.Path);

        directory.Exists.Should().BeTrue();
        directory.FullName.Should().Be(temp.Path);
        directory.Name.Should().Be(Path.GetFileName(temp.Path));
        directory.ToString().Should().Be(temp.Path);
        directory.DirectoryAttributes.Should().HaveFlag(FileAttributes.Directory);
        directory.GetFiles().Select(x => x.Name).Should().BeEquivalentTo("one.avi", "two.mkv");
        directory.GetDirectories().Select(x => x.Name).Should().BeEquivalentTo("Show", "Empty");

        // A file below it, by its path from the directory. It doesn't have to exist.
        var file = directory.GetFile(Path.Combine("Show", "three.avi"));
        file.FullName.Should().Be(temp.Combine("Show", "three.avi"));
        file.Exists.Should().BeTrue();
        directory.GetFile("missing.avi").Exists.Should().BeFalse();
    }

    [Fact]
    public void ADirectoryCanBeCreatedAndDeleted()
    {
        temp.CreateFile("Show", "Season 1", "one.avi");
        var created = new DirectoryInfoWrap(new DirectoryInfo(temp.Combine("New", "Season 1")));
        created.Exists.Should().BeFalse();

        created.Create();
        Directory.Exists(temp.Combine("New", "Season 1")).Should().BeTrue();

        new DirectoryInfoWrap(temp.Combine("Show")).Delete(true);
        Directory.Exists(temp.Combine("Show")).Should().BeFalse();
    }
}
