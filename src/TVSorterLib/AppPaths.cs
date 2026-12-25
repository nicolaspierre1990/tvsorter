// --------------------------------------------------------------------------------------------------------------------
// <copyright file="AppPaths.cs" company="TVSorter">
//   2025 - Andrew Jackson & Nicolas Pierre
// </copyright>
// <summary>
//   The folders where TVSorter keeps its data.
// </summary>
// --------------------------------------------------------------------------------------------------------------------

using System;
using System.IO;

namespace TVSorter;

/// <summary>
///     The folders where TVSorter keeps its data. They are outside the folder of the executable,
///     which an installed copy can't write to and which an update replaces.
/// </summary>
public static class AppPaths
{
    /// <summary>
    ///     The environment variable that overrides <see cref="DataDirectory" />, for a portable copy or a test run.
    /// </summary>
    public const string DataDirectoryVariable = "TVSORTER_DATA_DIR";

    private static readonly object MigrationLock = new();
    /// <summary>
    ///     The data directory that the legacy data was already looked for, so it is done once.
    /// </summary>
    private static string migratedDataDirectory;

    /// <summary>
    ///     Gets or sets the folder where an older version kept its data: next to the executable.
    ///     The tests point it somewhere else.
    /// </summary>
    internal static string LegacyDirectory { get; set; } = AppContext.BaseDirectory;

    /// <summary>
    ///     Gets the folder that holds all the data: %LocalAppData%\TVSorter, unless overridden.
    /// </summary>
    public static string DataDirectory
    {
        get
        {
            var overridden = Environment.GetEnvironmentVariable(DataDirectoryVariable);
            return string.IsNullOrWhiteSpace(overridden)
                ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TVSorter")
                : Path.GetFullPath(overridden);
        }
    }

    /// <summary>
    ///     Gets the path of the database file.
    /// </summary>
    public static string DatabaseFile => Path.Combine(DataDirectory, "Data", "tvsorter.db");

    /// <summary>
    ///     Gets the folder of the show images.
    /// </summary>
    public static string ImagesDirectory => Path.Combine(DataDirectory, "Images");

    /// <summary>
    ///     Gets the folder of the log files.
    /// </summary>
    public static string LogsDirectory => Path.Combine(DataDirectory, "logs");

    /// <summary>
    ///     Copies the database and the images that an older version kept next to the executable to
    ///     the data folder, if the data folder has no database yet. The old files are left in place.
    /// </summary>
    /// <returns>True if a database was copied.</returns>
    public static bool MigrateLegacyData()
    {
        lock (MigrationLock)
        {
            var dataDirectory = DataDirectory;
            if (migratedDataDirectory == dataDirectory || File.Exists(DatabaseFile))
            {
                migratedDataDirectory = dataDirectory;
                return false;
            }

            migratedDataDirectory = dataDirectory;

            var legacyDatabase = Path.Combine(LegacyDirectory, "Data", "tvsorter.db");
            if (!File.Exists(legacyDatabase) ||
                string.Equals(Path.GetFullPath(legacyDatabase), Path.GetFullPath(DatabaseFile), StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(DatabaseFile)!);
            File.Copy(legacyDatabase, DatabaseFile);

            var legacyImages = Path.Combine(LegacyDirectory, "Images");
            if (Directory.Exists(legacyImages))
            {
                Directory.CreateDirectory(ImagesDirectory);
                foreach (var image in Directory.GetFiles(legacyImages))
                {
                    File.Copy(image, Path.Combine(ImagesDirectory, Path.GetFileName(image)), overwrite: false);
                }
            }

            return true;
        }
    }
}
