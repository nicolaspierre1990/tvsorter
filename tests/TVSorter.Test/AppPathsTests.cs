using System;
using System.IO;
using AwesomeAssertions;
using Xunit;

namespace TVSorter.Test;

[Collection(DataDirectoryCollection.Name)]
public sealed class AppPathsTests : IDisposable
{
    private readonly TestDataDirectory directories = new();

    public void Dispose() => directories.Dispose();

    [Fact]
    public void TheDataDirectoryFollowsTheEnvironmentVariable()
    {
        AppPaths.DataDirectory.Should().Be(directories.Data);
        AppPaths.DatabaseFile.Should().Be(Path.Combine(directories.Data, "Data", "tvsorter.db"));
        AppPaths.ImagesDirectory.Should().Be(Path.Combine(directories.Data, "Images"));
        AppPaths.LogsDirectory.Should().Be(Path.Combine(directories.Data, "logs"));
    }

    [Fact]
    public void WithoutTheVariableTheDataIsInTheLocalApplicationData()
    {
        Environment.SetEnvironmentVariable(AppPaths.DataDirectoryVariable, null);

        AppPaths.DataDirectory.Should().Be(
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TVSorter"));
    }

    [Fact]
    public void LegacyDataIsCopiedOnce()
    {
        var legacyDatabase = Path.Combine(directories.Legacy, "Data", "tvsorter.db");
        Directory.CreateDirectory(Path.GetDirectoryName(legacyDatabase)!);
        File.WriteAllText(legacyDatabase, "the old database");
        Directory.CreateDirectory(Path.Combine(directories.Legacy, "Images"));
        File.WriteAllText(Path.Combine(directories.Legacy, "Images", "1.jpg"), "an image");

        AppPaths.MigrateLegacyData().Should().BeTrue();

        File.ReadAllText(AppPaths.DatabaseFile).Should().Be("the old database");
        File.ReadAllText(Path.Combine(AppPaths.ImagesDirectory, "1.jpg")).Should().Be("an image");
        File.Exists(legacyDatabase).Should().BeTrue("the old files are left where they were");

        AppPaths.MigrateLegacyData().Should().BeFalse("it was already done");
    }

    [Fact]
    public void WithoutLegacyDataNothingIsCopied()
    {
        AppPaths.MigrateLegacyData().Should().BeFalse();

        File.Exists(AppPaths.DatabaseFile).Should().BeFalse();
    }

    [Fact]
    public void AnExistingDatabaseIsNotReplaced()
    {
        var legacyDatabase = Path.Combine(directories.Legacy, "Data", "tvsorter.db");
        Directory.CreateDirectory(Path.GetDirectoryName(legacyDatabase)!);
        File.WriteAllText(legacyDatabase, "the old database");
        Directory.CreateDirectory(Path.GetDirectoryName(AppPaths.DatabaseFile)!);
        File.WriteAllText(AppPaths.DatabaseFile, "the current database");

        AppPaths.MigrateLegacyData().Should().BeFalse();

        File.ReadAllText(AppPaths.DatabaseFile).Should().Be("the current database");
    }
}
