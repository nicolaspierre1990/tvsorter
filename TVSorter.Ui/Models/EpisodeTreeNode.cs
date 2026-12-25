using System.Collections.Generic;
using System.Linq;

namespace TVSorter.Ui.Models;

/// <summary>
///     A node of the missing / duplicate episodes tree (show, season or episode).
/// </summary>
public class EpisodeTreeNode(string title, IEnumerable<EpisodeTreeNode>? children = null)
{
    public string Title { get; } = title;

    public IReadOnlyList<EpisodeTreeNode> Children { get; } = children?.ToList() ?? [];
}
