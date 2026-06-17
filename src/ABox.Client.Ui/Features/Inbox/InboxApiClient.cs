using System.Net.Http.Json;
using ABox.Client.Ui.Core.Data;

namespace ABox.Client.Ui.Features.Inbox;

/// <summary>
/// Typed client over the ABox server's inbox endpoints (live — the server exposes these today):
/// <c>GET /inbox</c>, <c>POST /inbox</c>, <c>POST /inbox/{id}/seen</c>, <c>POST /inbox/{id}/complete</c>.
/// The list read goes through <see cref="ApiQuery"/> (cached, deduped, stale-while-revalidate) exactly
/// like Projects; every mutation invalidates that key so the next read refetches. The per-head
/// <see cref="HttpClient"/> supplies the base address; <c>GetFromJsonAsync</c>'s case-insensitive web
/// defaults bind the server's camelCase JSON to <see cref="InboxItemView"/>.
/// </summary>
public sealed class InboxApiClient(HttpClient http, ApiQuery query)
{
    private const string InboxKey = "inbox";

    public Task<InboxItemView[]?> GetItemsAsync(CancellationToken ct = default) =>
        query.GetAsync(InboxKey,
            c => http.GetFromJsonAsync<InboxItemView[]>("inbox", c),
            staleTime: TimeSpan.FromSeconds(15), ct);

    public async Task<InboxItemView?> AddNoteAsync(AddNoteRequest request, CancellationToken ct = default)
    {
        var response = await http.PostAsJsonAsync("inbox", request, ct);
        response.EnsureSuccessStatusCode();
        Invalidate();
        return await response.Content.ReadFromJsonAsync<InboxItemView>(ct);
    }

    public Task<InboxItemView?> MarkSeenAsync(Guid id, CancellationToken ct = default) =>
        PostActionAsync($"inbox/{id}/seen", ct);

    public Task<InboxItemView?> CompleteAsync(Guid id, CancellationToken ct = default) =>
        PostActionAsync($"inbox/{id}/complete", ct);

    // The seen/complete transitions are bodyless POSTs that echo back the updated item.
    private async Task<InboxItemView?> PostActionAsync(string route, CancellationToken ct)
    {
        var response = await http.PostAsync(route, content: null, ct);
        response.EnsureSuccessStatusCode();
        Invalidate();
        return await response.Content.ReadFromJsonAsync<InboxItemView>(ct);
    }

    // Drop the cached list so the next read refetches — wired to Refresh and to every mutation.
    public void Invalidate() => query.Invalidate(InboxKey);
}
