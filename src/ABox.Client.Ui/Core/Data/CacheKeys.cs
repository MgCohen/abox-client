namespace ABox.Client.Ui.Core.Data;

/// <summary>
/// The single source of truth for <see cref="ApiQuery"/> cache keys. Bare string literals
/// scattered across feature clients invite typos and collisions; centralizing them here keeps
/// the whole key space — and the invalidation fan-out — readable in one place. The <c>:</c>
/// segment convention (e.g. <c>tasks:{id}</c>) is what <see cref="ApiQuery.InvalidatePrefix"/>
/// matches on.
/// </summary>
public static class CacheKeys
{
    public const string Projects = "projects";
    public const string Inbox = "inbox";

    public static string Tasks(Guid projectId) => $"tasks:{projectId}";
    public static string Agents(Guid projectId) => $"agents:{projectId}";
    public static string Kpis(Guid projectId) => $"kpis:{projectId}";
}
