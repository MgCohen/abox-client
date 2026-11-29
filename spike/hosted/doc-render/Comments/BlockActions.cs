namespace DocRender.Comments;

/// <summary>One entry in the block context menu. <see cref="Invoke"/> receives the session and
/// the block the menu was opened on, and does whatever the action does (open the thread dialog,
/// later: copy a reference, react, show agent-attached metadata, …).</summary>
public sealed record BlockAction(string Icon, string Label, Action<DocCommentSession, BlockRef> Invoke);

/// <summary>
/// The block context menu, data-driven: BlockMenu renders whatever is listed here, so growing the
/// menu never touches a component. A new thread-flavored option is two lines in THIS file — its
/// <see cref="ThreadKind"/> (what the dialog says) and its <see cref="BlockAction"/> (the menu
/// row); an action is also free to do something else entirely with the session/block it receives.
/// All flavors land in the same per-block thread, tagging their entries by kind.
/// </summary>
public static class BlockActions
{
    /// <summary>Public: the 💬 nudge (BlockShell) opens this thread directly — the menu is the
    /// right-click's job; a click on the nudge shouldn't detour through it.</summary>
    public static readonly ThreadKind Comment = new("comment", "comments", "Leave a comment on this block…", "Comment");
    private static readonly ThreadKind Feedback = new("feedback", "feedback", "What should change about this block?", "Send feedback");
    private static readonly ThreadKind Question = new("question", "questions", "Ask a question about this block…", "Ask");

    public static readonly IReadOnlyList<BlockAction> All =
    [
        new("💬", "Comments", (s, b) => s.OpenThread(b, Comment)),
        new("📣", "Give feedback", (s, b) => s.OpenThread(b, Feedback)),
        new("❓", "Ask a question", (s, b) => s.OpenThread(b, Question)),
    ];
}
