namespace ABox.Client.Ui.Features.Inbox;

// STUB MIRROR of the server's ABox.Features.Inbox.Contracts.AddNoteRequest (POST /inbox body).
// Delete on swap alongside InboxItemView when the inbox contract is vendored (see that file).
public sealed record AddNoteRequest(string? Title, IReadOnlyList<string>? Tags);
