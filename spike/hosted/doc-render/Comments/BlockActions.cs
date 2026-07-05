namespace DocRender.Comments;

/// <summary>One entry in the block context menu. <see cref="Invoke"/> receives the session and
/// the block the menu was opened on, and does whatever the action does (open the thread dialog,
/// later: copy a reference, react, show agent-attached metadata, …).</summary>
public sealed record BlockAction(string Icon, string Label, Action<DocCommentSession, BlockRef> Invoke);

/// <summary>
/// The block context menu, data-driven: BlockMenu renders whatever is listed here, so growing the
/// menu is one line — no component changes. Two actions for now; both land in the same per-block
/// thread (CommentDialog), just framed differently and tagging their entries by kind.
/// </summary>
public static class BlockActions
{
    public static readonly IReadOnlyList<BlockAction> All =
    [
        new("💬", "Comments", (s, b) => s.OpenThread(b, ThreadMode.Comments)),
        new("📣", "Give feedback", (s, b) => s.OpenThread(b, ThreadMode.Feedback)),
    ];
}
