using System;
using System.IO;
using Xunit;

namespace TVSorter.Test;

/// <summary>
///     The tests that set the data directory. It is set for the whole process, so they must not run
///     next to each other.
/// </summary>
[CollectionDefinition(Name)]
public sealed class DataDirectoryCollection
{
    public const string Name = "Data directory";
}

/// <summary>
///     Points the application at a data directory and a legacy directory of its own, both empty, and
///     removes them again when disposed.
/// </summary>
public sealed class TestDataDirectory : IDisposable
{
    private readonly string previousDataDirectory = Environment.GetEnvironmentVariable(AppPaths.DataDirectoryVariable);

    private readonly string previousLegacyDirectory = AppPaths.LegacyDirectory;

    public TestDataDirectory()
    {
        Root = Path.Combine(Path.GetTempPath(), "TVSorterTest-" + Guid.NewGuid().ToString("N"));
        Data = Path.Combine(Root, "data");
        Legacy = Path.Combine(Root, "legacy");
        Directory.CreateDirectory(Legacy);

        Environment.SetEnvironmentVariable(AppPaths.DataDirectoryVariable, Data);
        AppPaths.LegacyDirectory = Legacy;
    }

    public string Root { get; }

    /// <summary>
    ///     Gets the data directory. It doesn't exist until the application creates it.
    /// </summary>
    public string Data { get; }

    /// <summary>
    ///     Gets the directory where an older version would have kept its data.
    /// </summary>
    public string Legacy { get; }

    public void Dispose()
    {
        Environment.SetEnvironmentVariable(AppPaths.DataDirectoryVariable, previousDataDirectory);
        AppPaths.LegacyDirectory = previousLegacyDirectory;

        // The connection pool keeps the database file open.
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        Directory.Delete(Root, true);
    }
}

/// <summary>
///     A temporary directory that is removed again when disposed.
/// </summary>
public sealed class TempDirectory : IDisposable
{
    public TempDirectory() => Directory.CreateDirectory(Path);

    public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "TVSorterTest-" + Guid.NewGuid().ToString("N"));

    /// <summary>
    ///     Creates a subdirectory and returns its path.
    /// </summary>
    public string CreateDirectory(params string[] names)
    {
        var path = Combine(names);
        Directory.CreateDirectory(path);
        return path;
    }

    /// <summary>
    ///     Creates a file, with the directories above it, and returns its path.
    /// </summary>
    public string CreateFile(params string[] names)
    {
        var path = Combine(names);
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "content of " + System.IO.Path.GetFileName(path));
        return path;
    }

    public string Combine(params string[] names) => System.IO.Path.Combine([Path, .. names]);

    public void Dispose() => Directory.Delete(Path, true);
}
