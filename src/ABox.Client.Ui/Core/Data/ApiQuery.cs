namespace ABox.Client.Ui.Core.Data;

/// <summary>
/// A tiny TanStack-Query-style cache for server reads: keyed in-memory storage with request
/// de-duplication and stale-while-revalidate. Registered singleton (one per app/user on WASM),
/// so every widget asking for the same key shares one cache entry — and, while a fetch is in
/// flight, one request. Subscribers re-render on <see cref="OnChange"/>. In-memory only: it
/// survives navigation, not a reload (see docs/client-architecture.md).
/// </summary>
public sealed class ApiQuery
{
    private sealed class Entry
    {
        public object? Data;
        public bool HasData;
        public DateTimeOffset FetchedAt;
        public Task? InFlight;
    }

    private readonly Dictionary<string, Entry> _cache = new(StringComparer.Ordinal);
    private readonly Func<DateTimeOffset> _now;

    public ApiQuery() : this(() => DateTimeOffset.UtcNow) { }

    // Clock seam for deterministic staleTime tests; production uses UtcNow.
    internal ApiQuery(Func<DateTimeOffset> clock) => _now = clock;

    /// <summary>Raised after a fetch stores new data or a key is invalidated. Widgets subscribe to re-render.</summary>
    public event Action? OnChange;

    /// <summary>
    /// Returns the value for <paramref name="key"/>. Fresh cache → returned immediately, no request.
    /// Stale cache → the cached value is returned now and a single background revalidation runs
    /// (stale-while-revalidate), notifying <see cref="OnChange"/> when it lands. No cache yet → awaits
    /// the fetch, sharing one in-flight request across concurrent callers.
    /// </summary>
    public Task<T> GetAsync<T>(string key, Func<CancellationToken, Task<T>> fetch, TimeSpan staleTime, CancellationToken ct = default)
    {
        if (!_cache.TryGetValue(key, out var entry))
            _cache[key] = entry = new Entry();

        if (entry.HasData)
        {
            // Stale and nothing already refreshing → revalidate in the background (deduped).
            if (_now() - entry.FetchedAt >= staleTime && entry.InFlight is null)
                _ = RevalidateAsync(key, entry, fetch, ct);

            // Fresh or stale, we have a value — hand it back now (stale-while-revalidate).
            return Task.FromResult((T)entry.Data!);
        }

        // No value yet: share an in-flight first load if one exists, else start one.
        if (entry.InFlight is Task<T> inFlight)
            return inFlight;

        return FirstLoadAsync(key, entry, fetch, ct);
    }

    private async Task<T> FirstLoadAsync<T>(string key, Entry entry, Func<CancellationToken, Task<T>> fetch, CancellationToken ct)
    {
        var task = fetch(ct);
        entry.InFlight = task;
        try
        {
            var data = await task;
            Commit(key, entry, data);
            return data; // the caller asked for this value even if its entry was invalidated mid-flight.
        }
        finally
        {
            if (ReferenceEquals(entry.InFlight, task))
                entry.InFlight = null;
        }
    }

    private async Task RevalidateAsync<T>(string key, Entry entry, Func<CancellationToken, Task<T>> fetch, CancellationToken ct)
    {
        var task = fetch(ct);
        entry.InFlight = task;
        try
        {
            var data = await task;
            Commit(key, entry, data);
        }
        catch
        {
            // Background revalidation failed: keep showing the last good value.
        }
        finally
        {
            if (ReferenceEquals(entry.InFlight, task))
                entry.InFlight = null;
        }
    }

    // Store a fetched value only if `entry` is still the one cached under `key`. An Invalidate (or
    // a replacing read) during the fetch orphans `entry`; a late response must not resurrect it or
    // notify. Single-threaded scheduler, so this is an identity check, not a lock.
    private void Commit<T>(string key, Entry entry, T data)
    {
        if (!ReferenceEquals(_cache.GetValueOrDefault(key), entry))
            return;

        Store(entry, data);
        OnChange?.Invoke();
    }

    private void Store<T>(Entry entry, T data)
    {
        entry.Data = data;
        entry.HasData = true;
        entry.FetchedAt = _now();
    }

    /// <summary>
    /// Replaces a cached value in place via <paramref name="update"/> and marks it fresh, then
    /// notifies subscribers — so a mutation that already knows the new state (e.g. a server-echoed
    /// item) can patch the cache instead of forcing a refetch. No-op if the key has no data yet
    /// (nothing to patch); the caller's next read then fetches as usual.
    /// </summary>
    public void SetData<T>(string key, Func<T, T> update)
    {
        if (!_cache.TryGetValue(key, out var entry) || !entry.HasData)
            return;

        Store(entry, update((T)entry.Data!));
        OnChange?.Invoke();
    }

    /// <summary>Drops one key so the next read refetches (e.g. after a mutation or a manual refresh).</summary>
    public void Invalidate(string key)
    {
        if (_cache.Remove(key))
            OnChange?.Invoke();
    }

    /// <summary>Drops every key under a prefix (e.g. <c>"tasks:"</c>) in one shot.</summary>
    public void InvalidatePrefix(string prefix)
    {
        var removed = _cache.Keys.Where(k => k.StartsWith(prefix, StringComparison.Ordinal)).ToList();
        foreach (var key in removed)
            _cache.Remove(key);

        if (removed.Count > 0)
            OnChange?.Invoke();
    }
}
