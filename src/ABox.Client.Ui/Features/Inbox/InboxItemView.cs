namespace ABox.Client.Ui.Features.Inbox;

// STUB MIRROR of the server's ABox.Features.Inbox.Contracts.InboxItemView (GET /inbox).
// The inbox contract is not vendored into lib/contracts yet — re-run tools/sync-contracts.ps1
// to publish ABox.Inbox.Contracts.dll, then delete this file and bind the vendored record
// (the JSON shape is identical, so the API client + components keep working unchanged).
// Shape kept byte-for-byte in sync with the server: id/title/tags/createdAt/seenAt/completedAt.
public sealed record InboxItemView(
    Guid Id,
    string Title,
    IReadOnlyList<string> Tags,
    DateTimeOffset CreatedAt,
    DateTimeOffset? SeenAt,
    DateTimeOffset? CompletedAt);
