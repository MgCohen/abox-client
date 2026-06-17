using System.Net.Http.Json;
using ABox.Client.Ui.Core.Data;

namespace ABox.Client.Ui.Features.Inbox;

/// <summary>
/// Typed client over the ABox server's inbox endpoints (live — the server exposes these today):
/// <c>GET /inbox</c>, <c>POST /inbox</c>, <c>POST /inbox/{id}/seen</c>, <c>POST /inbox/{id}/complete</c>.
/// The list read goes through <see cref="ApiQuery"/> (cached, deduped, stale-while-revalidate) like
/// Projects. Every mutation echoes the updated item, so it patches that item straight into the cached
/// list (<see cref="ApiQuery.SetData{T}"/>) rather than invalidating — one round-trip, no forced refetch,
/// atomic. The per-head <see cref="HttpClient"/> supplies the base address; <c>GetFromJsonAsync</c>'s
/// case-insensitive web defaults bind the server's camelCase JSON to <see cref="InboxItemView"/>.
/// </summary>
public sealed class InboxApiClient(HttpClient http, ApiQuery query)
{
    private const string InboxKey = "inbox";

    public Task<InboxItemView[]?> GetItemsAsync(CancellationToken ct = default) =>
        query.GetAsync(InboxKey,
            c => http.GetFromJsonAsync<InboxItemView[]>("inbox", c),
            staleTime: TimeSpan.FromSeconds(15), ct); // shorter than Projects' 30s — an inbox churns faster.

    public async Task AddNoteAsync(AddNoteRequest request, CancellationToken ct = default) =>
        await PatchFromAsync(await http.PostAsJsonAsync("inbox", request, ct), prepend: true, ct);

    public async Task MarkSeenAsync(Guid id, CancellationToken ct = default) =>
        await PatchFromAsync(await http.PostAsync($"inbox/{id}/seen", content: null, ct), prepend: false, ct);

    public async Task CompleteAsync(Guid id, CancellationToken ct = default) =>
        await PatchFromAsync(await http.PostAsync($"inbox/{id}/complete", content: null, ct), prepend: false, ct);

    // Splice the server-echoed item into the cached list: a new note is prepended; an updated one
    // replaces its entry by id. No-op against an unloaded cache — the page's next read fetches then.
    private async Task PatchFromAsync(HttpResponseMessage response, bool prepend, CancellationToken ct)
    {
        response.EnsureSuccessStatusCode();
        var item = await response.Content.ReadFromJsonAsync<InboxItemView>(ct);
        if (item is null)
            return;

        query.SetData<InboxItemView[]?>(InboxKey, items =>
        {
            var current = items ?? [];
            return prepend
                ? [item, .. current]
                : [.. current.Select(existing => existing.Id == item.Id ? item : existing)];
        });
    }

    // Drop the cached list so the next read refetches — wired to the Refresh button.
    public void Invalidate() => query.Invalidate(InboxKey);
}
