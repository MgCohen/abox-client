# Caching plan — ApiQuery fixes & improvements

Format per item: **What · Why · Change · Expected result**. Scoped to a small Blazor WASM app: single-threaded scheduler (no real thread races), ~5 keys, cache dies on reload *by design*, three of five keyed features still stub-backed. Scoped down from 11 items after a maintainability review — see "Deferred" for punted items and their triggers.

## Do now (minimal defensible subset, <1 day)

### 1. Live re-read on OnChange
- **What:** components re-read the cache when `OnChange` fires, instead of re-rendering a stale field.
- **Why:** widgets (`ActiveTasksWidget`, `AgentsWidget`, `KpiStripWidget`, `ProjectSummaryWidget`) subscribe to `OnChange` but only `StateHasChanged` against a field assigned once in `OnParametersSetAsync` → revalidated data is fetched, stored, never shown. Subscription is decorative; "live from the ABox server" (every widget/page header) is false.
- **Change:** `OnChanged` re-invokes the API client and reassigns the field, then `StateHasChanged`. Add the same subscription (+`IDisposable` unsubscribe) to `InboxPage`/`ProjectsListPage`. Keep fetch logic in the component/client — do **not** push it into `ApiQuery`.
- **Expected result:** background revalidations visibly repaint; "live" becomes true. Subscribers stay trivial (no throwing handler), so no multicast hardening needed.

### 2. Identity-guard the commit
- **What:** a fetch continuation only commits if its entry is still the one in the cache.
- **Why:** `Invalidate("k")` removes the entry; a later read installs a new one; the original `FirstLoadAsync`/`RevalidateAsync` continuation still `Store`s on the orphaned entry and fires `OnChange`. The `ReferenceEquals(entry.InFlight, task)` guard checks the orphan, so a late stale response can win. Reachable via Refresh. (Single-threaded: this is an identity mismatch, not a data race.)
- **Change:** thread `key` into the continuation; before `Store`/`OnChange`, check `ReferenceEquals(_cache.GetValueOrDefault(key), entry)`. No epoch counter. `SetData` mutates in place (same entry) so needs no guard.
- **Expected result:** invalidated data never resurrects; Refresh is correct. Add a test: invalidate-during-flight does not store.

### 3. SetData edge fixes
- **What:** dedupe prepend by id; resolve the cold-cache no-op.
- **Why:** `SetData` no-ops on an unloaded key (`ApiQuery.cs:113`), so `PatchFromAsync` (`InboxApiClient.cs:42`) silently drops an optimistic patch (masked only by the page's re-read). `prepend: [item, ..current]` has no dup-id guard → an echo for an existing item double-rows.
- **Change:** dedupe-by-id on prepend (2 lines). For cold cache: either seed `[item]` or document `SetData` as best-effort behind the guaranteed re-read. Drop "sort with the server's key" — the client can't know it; the re-read is the honest contract.
- **Expected result:** no double rows; optimistic patch contract is explicit and self-healing.

### 4. CacheKeys constants
- **What:** centralize cache keys.
- **Why:** keys are bare string literals scattered across clients (`"inbox"`, `"projects"`, `$"tasks:{id}"`) — typo/collision risk; no single place to read invalidation fan-out.
- **Change:** `static class CacheKeys` with consts/methods returning the strings; route `GetAsync`/`Invalidate`/`SetData` through it. No typed-key wrapper, no per-entry `Type` guard, no arch-test.
- **Expected result:** typos impossible; invalidation surface readable in one file.

### 5. Failure cooldown (only if observed)
- **What:** stop re-revalidating a failing key on every read.
- **Why:** `GetAsync` kicks a fresh `RevalidateAsync` on every read of a stale entry, so a server-down widget re-rendering repeatedly fires fetches.
- **Change:** one `LastFailureAt` field on `Entry`; skip revalidation within a short cooldown. No retry ladder / exponential backoff.
- **Expected result:** no fetch storm when the server is down. Skip entirely unless a storm is actually seen.

## Deferred (punt until the trigger fires)

| Item | Trigger to revisit | Why not now |
|------|--------------------|-------------|
| Per-caller cancellation isolation | A caller actually threads a real `CancellationToken` (e.g. nav-cancel) | Every consumer passes `default` today; 2-line change when needed. |
| gcTime eviction + size cap | Per-id keys (`tasks:{id}` etc.) explode to thousands | 5 keys, GC + reload already bound memory. |
| OnChange exception isolation | A subscriber that can throw is added | After item 1, subscribers are trivial `StateHasChanged` calls. |
| Shared async-state UI component | Separate UI-cleanup plan | Component-layer UX, not caching; shifts once item 1 lands. |
| Server Output Caching + ETags | Tracked in `ABox.Server` backlog | Different repo; zero client-cache code; only pays off once client does conditional reads. |
| IndexedDB persistence | A measured reload-flash complaint | Contradicts the "dies on reload" design (`ApiQuery.cs:7-8`); highest complexity-to-value. |

## Sequencing
Items 1 → 2 → 3 → 4 in order; item 5 only on demand. Items 1, 2 ship with `ApiQuery`/component tests. Total well under a day.
