namespace ABox.Client.Ui.Core.Formatting;

/// <summary>
/// Formats a timestamp as a short, human "time ago" string ("just now", "3m ago", "5h ago",
/// "2d ago"). Display-only and project-neutral — lives in Core so any feed/notes view can reuse
/// it instead of re-deriving the same buckets. The <paramref name="now"/> overload keeps it
/// deterministic for tests (mirrors <see cref="Data.ApiQuery"/>'s clock seam).
/// </summary>
public static class RelativeTime
{
    public static string Format(DateTimeOffset when) => Format(when, DateTimeOffset.UtcNow);

    public static string Format(DateTimeOffset when, DateTimeOffset now)
    {
        var delta = now - when;
        if (delta < TimeSpan.FromMinutes(1)) return "just now";
        if (delta < TimeSpan.FromHours(1)) return $"{(int)delta.TotalMinutes}m ago";
        if (delta < TimeSpan.FromDays(1)) return $"{(int)delta.TotalHours}h ago";
        return $"{(int)delta.TotalDays}d ago";
    }
}
