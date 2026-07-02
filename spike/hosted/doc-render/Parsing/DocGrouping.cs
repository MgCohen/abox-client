namespace DocRender.Parsing;

/// <summary>
/// Turns a flat block list into its groups, using each block's <see cref="DocBlock.Group"/> tag (the
/// agreed wire format — a <c>group:</c> in the hidden meta comment). Blocks sharing a group value are
/// bucketed into one <see cref="DocGroup"/>, in first-appearance order; the group's label is the tag
/// value verbatim (the v1 decision — see docs/doc-engine-render-findings.md §3). Ungrouped blocks are
/// ignored here (the doc view renders them inline).
/// </summary>
public static class DocGrouping
{
    public static IReadOnlyList<DocGroup> Groups(IReadOnlyList<DocBlock> blocks)
    {
        var order = new List<string>();
        var buckets = new Dictionary<string, List<DocBlock>>();

        foreach (var block in blocks)
        {
            if (block.Group is not { } label) continue;
            if (!buckets.TryGetValue(label, out var list))
            {
                list = new List<DocBlock>();
                buckets[label] = list;
                order.Add(label);
            }
            list.Add(block);
        }

        return order.Select(label => new DocGroup(label, buckets[label])).ToList();
    }

    /// <summary>Does this document use any group tags? (drives whether the doc view shows tabs).</summary>
    public static bool HasGroups(IReadOnlyList<DocBlock> blocks) => blocks.Any(b => b.Group is not null);
}
