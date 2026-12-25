// --------------------------------------------------------------------------------------------------------------------
// <copyright file="TaskProgress.cs" company="TVSorter">
//   2025 - Andrew Jackson & Nicolas Pierre
// </copyright>
// <summary>
//   Reports the progress of long running tasks of the library.
// </summary>
// --------------------------------------------------------------------------------------------------------------------

using System;

namespace TVSorter;

/// <summary>
///     Reports the progress of long running tasks of the library. Like the <see cref="Logger" />,
///     it is a static event that an interface can subscribe to while it runs a task.
/// </summary>
public static class TaskProgress
{
    /// <summary>
    ///     Occurs when a task has progressed.
    /// </summary>
    public static event EventHandler<TaskProgressEventArgs> ProgressChanged;

    /// <summary>
    ///     Reports the progress of a task.
    /// </summary>
    /// <param name="sender">
    ///     The sender of the report.
    /// </param>
    /// <param name="current">
    ///     The number of items that are done.
    /// </param>
    /// <param name="total">
    ///     The total number of items, 0 when it is not known.
    /// </param>
    /// <param name="item">
    ///     A description of the item that is being worked on, if any.
    /// </param>
    public static void Report(object sender, int current, int total, string item = null)
        => ProgressChanged?.Invoke(sender, new TaskProgressEventArgs(current, total, item));
}

/// <summary>
///     The task progress event args.
/// </summary>
/// <param name="current">
///     The number of items that are done.
/// </param>
/// <param name="total">
///     The total number of items, 0 when it is not known.
/// </param>
/// <param name="item">
///     A description of the item that is being worked on, if any.
/// </param>
public class TaskProgressEventArgs(int current, int total, string item) : EventArgs
{
    /// <summary>
    ///     Gets the number of items that are done.
    /// </summary>
    public int Current { get; } = current;

    /// <summary>
    ///     Gets the total number of items, 0 when it is not known.
    /// </summary>
    public int Total { get; } = total;

    /// <summary>
    ///     Gets a description of the item that is being worked on, if any.
    /// </summary>
    public string Item { get; } = item;

    /// <summary>
    ///     Gets a value indicating whether the total is known, so the progress can be shown as a fraction.
    /// </summary>
    public bool IsDeterminate => Total > 0;
}
