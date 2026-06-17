using ABox.Client.Ui.Core.Data;

namespace ABox.Client.Ui.Tests;

public class ApiQueryTests
{
    private static readonly TimeSpan Stale = TimeSpan.FromSeconds(30);

    [Fact]
    public async Task Fresh_cache_hit_does_not_refetch()
    {
        var clock = new[] { DateTimeOffset.UnixEpoch };
        var calls = 0;
        var query = new ApiQuery(() => clock[0]);
        Task<int> Fetch(CancellationToken _) { calls++; return Task.FromResult(42); }

        var first = await query.GetAsync("k", Fetch, Stale);
        var second = await query.GetAsync("k", Fetch, Stale);

        Assert.Equal(42, first);
        Assert.Equal(42, second);
        Assert.Equal(1, calls); // second read served from cache
    }

    [Fact]
    public async Task Concurrent_first_loads_share_one_request()
    {
        var clock = new[] { DateTimeOffset.UnixEpoch };
        var calls = 0;
        var gate = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var query = new ApiQuery(() => clock[0]);
        Task<int> Fetch(CancellationToken _) { calls++; return gate.Task; }

        var a = query.GetAsync("k", Fetch, Stale);
        var b = query.GetAsync("k", Fetch, Stale);
        gate.SetResult(7);

        Assert.Equal(7, await a);
        Assert.Equal(7, await b);
        Assert.Equal(1, calls); // deduped to a single in-flight request
    }

    [Fact]
    public async Task Stale_entry_returns_cached_value_then_revalidates_in_background()
    {
        var clock = new[] { DateTimeOffset.UnixEpoch };
        var calls = 0;
        var query = new ApiQuery(() => clock[0]);

        var first = await query.GetAsync("k", _ => { calls++; return Task.FromResult(1); }, Stale);
        Assert.Equal(1, first);

        clock[0] = clock[0].AddSeconds(31); // now stale

        var revalidated = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        query.OnChange += () => revalidated.TrySetResult();
        var gate = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);

        // Stale-while-revalidate: returns the old value immediately, kicks off a background refetch.
        var stale = await query.GetAsync("k", _ => { calls++; return gate.Task; }, Stale);
        Assert.Equal(1, stale);
        Assert.Equal(2, calls); // revalidation request started

        gate.SetResult(2);
        await revalidated.Task; // background revalidation landed + notified

        var fresh = await query.GetAsync("k", _ => { calls++; return Task.FromResult(99); }, Stale);
        Assert.Equal(2, fresh); // serves the revalidated value, no new request
        Assert.Equal(2, calls);
    }

    [Fact]
    public async Task Invalidate_forces_the_next_read_to_refetch()
    {
        var clock = new[] { DateTimeOffset.UnixEpoch };
        var calls = 0;
        var value = 1;
        var query = new ApiQuery(() => clock[0]);
        Task<int> Fetch(CancellationToken _) { calls++; return Task.FromResult(value); }

        await query.GetAsync("k", Fetch, Stale);
        value = 9;
        query.Invalidate("k");
        var after = await query.GetAsync("k", Fetch, Stale);

        Assert.Equal(9, after);
        Assert.Equal(2, calls);
    }

    [Fact]
    public async Task SetData_patches_cache_in_place_without_refetching()
    {
        var clock = new[] { DateTimeOffset.UnixEpoch };
        var calls = 0;
        var query = new ApiQuery(() => clock[0]);
        Task<int> Fetch(CancellationToken _) { calls++; return Task.FromResult(1); }

        await query.GetAsync("k", Fetch, Stale);
        var notified = false;
        query.OnChange += () => notified = true;

        query.SetData<int>("k", v => v + 41);
        var after = await query.GetAsync("k", Fetch, Stale);

        Assert.Equal(42, after);
        Assert.Equal(1, calls);   // patched in place — no refetch
        Assert.True(notified);    // subscribers told to repaint
    }

    [Fact]
    public void SetData_is_a_noop_when_the_key_has_no_data()
    {
        var query = new ApiQuery(() => DateTimeOffset.UnixEpoch);
        var notified = false;
        query.OnChange += () => notified = true;

        query.SetData<int>("missing", _ => 7);

        Assert.False(notified); // nothing to patch, nobody notified
    }

    [Fact]
    public async Task Invalidate_during_a_first_load_drops_the_in_flight_result()
    {
        var clock = new[] { DateTimeOffset.UnixEpoch };
        var query = new ApiQuery(() => clock[0]);
        var gate = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var notified = 0;
        query.OnChange += () => notified++;

        var read = query.GetAsync("k", _ => gate.Task, Stale); // in flight
        query.Invalidate("k");                                 // orphan the entry (1 OnChange)
        var notifiedAfterInvalidate = notified;
        gate.SetResult(99);

        Assert.Equal(99, await read);                          // caller still gets the value it asked for
        Assert.Equal(notifiedAfterInvalidate, notified);       // ...but the orphaned commit did NOT notify

        var calls = 0;
        var after = await query.GetAsync("k", _ => { calls++; return Task.FromResult(7); }, Stale);
        Assert.Equal(7, after); // the stale 99 was not stored — next read refetches
        Assert.Equal(1, calls);
    }

    [Fact]
    public async Task SetData_marks_the_entry_fresh_so_a_stale_read_is_served_from_cache()
    {
        var clock = new[] { DateTimeOffset.UnixEpoch };
        var calls = 0;
        var query = new ApiQuery(() => clock[0]);
        Task<int> Fetch(CancellationToken _) { calls++; return Task.FromResult(1); }

        await query.GetAsync("k", Fetch, Stale);
        clock[0] = clock[0].AddSeconds(31); // would be stale...
        query.SetData<int>("k", _ => 5);    // ...but the patch restamps FetchedAt

        var after = await query.GetAsync("k", Fetch, Stale);

        Assert.Equal(5, after);
        Assert.Equal(1, calls); // fresh again — no background revalidation kicked off
    }
}
