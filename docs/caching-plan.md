# Caching plan — ApiQuery fixes & improvements

Format per item: **What · Why · Change · Expected result**. Ordered by priority. No code committed yet.

## P0 — correctness

### 1. Epoch guard on Entry
- **What:** stop in-flight fetches from committing to an invalidated/replaced cache entry.
- **Why:** `Invalidate("k")` mid-flight orphans the `Entry`; the fetch still runs `Store`/`OnChange`, and the invalidate-then-read path spawns a 2nd concurrent fetch → out-of-order response wins. Reachable via the Refresh button (`ApiQuery.cs` `FirstLoadAsync`/`RevalidateAsync`/`Invalidate`).
- **Change:** add `int Epoch` to `Entry`; bump on `Invalidate`/`InvalidatePrefix`/`SetData`; capture epoch before `await fetch`; only `Store`+`OnChange` if `ReferenceEquals(_cache[key], entry) && entry.Epoch == captured`.
- **Expected result:** stale fetch results are dropped; Refresh never resurrects invalidated data; one logical winner per key regardless of completion order. Add a test: invalidate-during-flight does not store.

### 2. Per-caller cancellation isolation
- **What:** one caller cancelling must not break others sharing the in-flight fetch.
- **Why:** shared `task` bakes in the first caller's `ct`; joiners' `ct` is ignored and a first-caller cancel throws `OperationCanceledException` into all joiners (`ApiQuery.cs` GetAsync dedup).
- **Change:** run the shared fetch with `CancellationToken.None` (or an internal linked token); each caller awaits via `task.WaitAsync(ct)`.
- **Expected result:** cancellation affects only the caller who asked; shared callers still resolve. Latent today (callers pass `default`), prevents a regression once real tokens are threaded.

## P1 — make SWR actually work

### 3. OnChange re-reads (or is removed)
- **What:** background revalidations should repaint, or drop the dead subscription.
- **Why:** widgets (`ActiveTasksWidget`, `ProjectSummaryWidget`, `AgentsWidget`, `KpiStripWidget`) subscribe to `OnChange` but only `StateHasChanged` against a read-once field → revalidated data never shown; idle widgets never even revalidate. `InboxPage`/`ProjectsListPage` don't subscribe → same gap.
- **Change:** `OnChanged` re-invokes the API client and reassigns the field, then `StateHasChanged`. Add an explicit `OnChange` subscription (with `IDisposable` unsubscribe) to `InboxPage`/`ProjectsListPage`. Alternatively delete the subscription and document these as read-once.
- **Expected result:** stale-while-revalidate visibly refreshes the screen; "live from the server" becomes true.

### 4. gcTime eviction + size cap
- **What:** evict inactive entries; bound cache size.
- **Why:** dictionary never evicts; per-id keys (`tasks:{id}`, `kpis:{id}`, `agents:{id}`) grow memory with browsing.
- **Change:** add `gcTime` (separate clock from `staleTime`); drop entries past `gcTime` with no recent read; LRU max-entries cap as backstop.
- **Expected result:** memory bounded in long sessions; matches TanStack's staleTime/gcTime split.

### 5. Retry with capped backoff
- **What:** transient fetch failures retry automatically.
- **Why:** a single network blip surfaces as an error panel; `RevalidateAsync` silently retries on every read with no backoff (retry storm when server down).
- **Change:** retry the fetch up to 3× with `min(1000·2^n, 30000)ms`; on exhausted retries, surface error (first load) or back off (revalidate). Stop the per-read revalidation storm by recording last-failure time.
- **Expected result:** resilient to blips; no error flash on recoverable failures; no quiet retry storm.

## P2 — hardening & scale

### 6. Typed key registry + invalidation map
- **What:** central, typed cache keys and documented invalidation ownership.
- **Why:** bare strings risk collisions/typos; `(T)` cast unchecked across differing `T`; no place owns cross-feature invalidation (e.g. task-complete → `kpis:{id}`).
- **Change:** `static class CacheKeys { Projects; Project(id); Tasks(id); Inbox; … }` returning typed keys; route all `GetAsync`/`Invalidate`/`SetData` through it; arch-test that keys come from the factory; store expected `Type` on `Entry` and throw a clear "key X bound as A, read as B" on mismatch.
- **Expected result:** no silent cache misses/clobbers; one place to reason about invalidation fan-out.

### 7. OnChange exception isolation
- **What:** a throwing subscriber must not break the publisher.
- **Why:** `OnChange?.Invoke()` is synchronous multicast inside fetch continuations; one throw aborts the awaiting caller and starves later subscribers.
- **Change:** iterate `GetInvocationList()`, try/catch per handler, log failures.
- **Expected result:** subscriber faults are contained; cache callers unaffected.

### 8. SetData contract clarified
- **What:** define optimistic-patch semantics for cold cache and ordering.
- **Why:** `SetData` no-ops on an unloaded key (patch silently dropped, masked only because the page re-reads); prepend/replace assumes the server's sort → items "jump" on next refetch (`InboxApiClient.PatchFromAsync`).
- **Change:** either seed `[item]` on cold key or document patch as best-effort behind a guaranteed re-read; sort the patched list with the same key the server uses; guard prepend against duplicate id.
- **Expected result:** optimistic state matches refetched state; no row jumps or double rows.

## P3 — UX & platform

### 9. Shared async-state component
- **What:** one loading / error+retry / empty / data wrapper for all surfaces.
- **Why:** pages have skeletons + Retry; widgets show a muted error with no retry; `KpiStripWidget` has no empty state; `null`-means-loading conflates states.
- **Change:** extract `<AsyncState>` with slots; render `InboxPage`/`ProjectsListPage` and all widgets through it; give widgets a retry callback and explicit load-state enum.
- **Expected result:** consistent loading/error/empty UX; every surface recoverable from a transient failure.

### 10. Server-side Output Caching + ETags (ABox.Server)
- **What:** cheap revalidation target for the client cache.
- **Why:** client refetches full payloads; with ETags it can revalidate via 304. Highest ROI overall.
- **Change:** add `AddOutputCache`/`UseOutputCache` + endpoint ETags on `/projects`, `/inbox`, etc.; tag-evict on mutation; HybridCache as the server data layer.
- **Expected result:** revalidations return bodyless 304s; less bandwidth; backs the client SWR loop.

### 11. IndexedDB persistence (optional)
- **What:** persist cache across reload.
- **Why:** in-memory singleton lost on WASM restart; dashboard flashes 4 spinners on reload.
- **Change:** thin `IJSInProcessRuntime` interop over IndexedDB (not localStorage — 5 MiB/sync); hydrate on construct; `maxAge` + `buster` key like `persistQueryClient`; batch interop.
- **Expected result:** instant reloads from persisted cache, revalidated in background.

## Explicitly out of scope
- ActualLab.Fusion / Phetch / Fluxor / Blazor-State — no adoption (Fusion too heavy, Phetch dormant, Redux libs orthogonal).
- HybridCache/IMemoryCache as the WASM client cache — server-only.
- Blazored.LocalStorage / TG.Blazor.IndexedDB — archived/abandoned.
- Cross-tab broadcast sync, structural sharing — low value in Blazor.

## Sequencing
P0 (1–2) → P1 (3–5) → P2 (6–8) → P3 (9–11). Items 1, 3, 4, 7 each ship with unit tests against `ApiQuery`.
