using Microsoft.VisualBasic.FileIO;
using System;
using System.IO;

namespace TVSorter.Ui.Services;

/// <summary>
///     Deletes files in a way that can be undone where the platform allows it.
/// </summary>
public static class FileRecycler
{
    /// <summary>
    ///     Gets a value indicating whether deleted files go to a recycle bin on this platform.
    /// </summary>
    public static bool CanRecycle => OperatingSystem.IsWindows();

    /// <summary>
    ///     Sends a file to the Recycle Bin. Windows deletes it permanently if its drive has no
    ///     Recycle Bin, as most network shares. Other platforms always delete it permanently.
    /// </summary>
    /// <param name="path">The full path of the file.</param>
    public static void Delete(string path)
    {
        if (OperatingSystem.IsWindows())
        {
            FileSystem.DeleteFile(path, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin);
        }
        else
        {
            File.Delete(path);
        }
    }
}
