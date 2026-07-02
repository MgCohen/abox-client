# Implementation plan — fold spikes into the Demo as a scalable host

**Goal.** Make `ABox.Morph.Demo` the single home for throwaway spikes, so that (a) adding
spike N+1 is a few one-line edits in known places, and (b) the demo's base download stays
**flat** no matter how many spikes accumulate. Retire the per-spike Cloudflare project
(`abox-doc-render`) — a spike deploys for free by riding the demo's existing deploy.

## The two properties we're buying

1. **Minimal per-spike setup.** Steady-state cost of a new spike ≈ create its project +
   one project-reference (auto via a glob'd `spike/hosted/` convention) + one manifest line
   (title/summary for the index). No new deploy, no new Cloudflare project, no matrix row.
2. **Flat base bundle (the real scaling lever).** Each spike is **lazy-loaded** on navigation
   to `/spikes/<slug>`. The demo's initial download never grows as spikes pile up — spike #12
   only downloads when someone opens it. Without this, "hold as many as we need" silently
   becomes "hold a handful before the demo feels heavy."

## Load-bearing decisions (and why)

- **Spikes stay their own RCL projects — not folders inside the demo.** Warnings-as-errors is a
  per-*assembly* flag; a spike keeps `TreatWarningsAsErrors=false` only by remaining its own
  csproj. Folding into the demo assembly would force every throwaway spike to be warning-clean
  and would merge every spike's dependency graph into the demo's. Keeping them as RCLs preserves
  the isolation that made spikes cheap; the demo just *aggregates* them.
- **Discovery is a one-line manifest, not runtime reflection.** A runtime reflection index would
  have to touch each spike's assembly to read its title — which **forces eager load** and defeats
  lazy loading. The manifest (plain strings: slug, title, summary, assembly file) lives in the
  demo, so the index page renders without pulling any spike code. This is *why* the list beats a
  reflection/attribute scan here — it's not just simpler, it's required for lazy loading to work.
- **Route convention `/spikes/<slug>`.** Namespaced routes make collisions structurally
  impossible and give the Router a clean prefix to key lazy-loading on.

---

## Phase 0 — Safe prep (no behavior change)

Independent of everything else; can land first.

1. Remove the `spike/doc-render → abox-doc-render` row from
   `.github/workflows/deploy-production.yml` (leaves `abox-app` + `abox-demo`).
2. **[Human / local — flag]** Retire the `abox-doc-render` Cloudflare Pages project
   (`wrangler pages project delete abox-doc-render`). *Cannot run in a cloud session — no
   Cloudflare creds here.* I'll leave a note; you or CI run it.
3. Docs: drop `abox-doc-render` from `docs/deploy-cloudflare-pages.md`'s app list; in `CLAUDE.md`
   note that `preview:demo` now also previews hosted spikes (the `preview:spike/doc-render` label
   path goes away — one preview label covers all spikes once folded).

## Phase 1 — Demo becomes a spike host (infra only, no spike moved yet)

Files under `src/ABox.Morph.Demo/`:

1. `Spikes/SpikeManifest.cs`
   ```csharp
   public record Spike(string Slug, string Title, string Summary, string AssemblyFile);
   public static class SpikeManifest
   {
       public static readonly IReadOnlyList<Spike> All = [ /* filled in Phase 3 */ ];
   }
   ```
2. `Pages/Spikes.razor` → `@page "/spikes"`. Renders a card per `SpikeManifest.All` entry,
   linking to `/spikes/{Slug}`. Pure metadata — pulls in no spike assembly.
3. `App.razor` — teach the Router to lazy-load:
   ```razor
   <Router AppAssembly="@typeof(App).Assembly"
           AdditionalAssemblies="@_loaded"
           OnNavigateAsync="@OnNavigateAsync">
   ```
   `OnNavigateAsync` matches `spikes/<slug>` against the manifest, calls
   `LazyAssemblyLoader.LoadAssembliesAsync([spike.AssemblyFile])`, and adds the result to
   `_loaded` so the Router can see the spike's `@page` routes.
4. `Program.cs` — register the two host services any spike may need (both one-time, not per-spike):
   - `builder.Services.AddScoped<LazyAssemblyLoader>()` (built-in).
   - `builder.Services.AddScoped(sp => new HttpClient { BaseAddress = new(builder.HostEnvironment.BaseAddress) });`
     (spikes fetch their own static assets; the demo has no HttpClient today).
5. Add a nav entry to `/spikes` in the demo's main layout.

## Phase 2 — Convert `doc-render` from app → RCL

Under `spike/doc-render/` (moved to `spike/hosted/doc-render/` in Phase 3):

1. **csproj**: SDK `Microsoft.NET.Sdk.BlazorWebAssembly` → `Microsoft.NET.Sdk.Razor`. Drop the
   `Components.WebAssembly` + `DevServer` package refs. **Keep**: `TreatWarningsAsErrors=false`,
   `ImplicitUsings`, `Markdig`, `ABox.Api`, the Morph project ref, and the `verify/**` exclusion.
2. **Delete the app bootstrap**: `Program.cs`, `App.razor`, `wwwroot/index.html`, and the
   `RootComponents`/host wiring — an RCL has no entry point.
3. **Catalog init moves to lazy self-init.** The old `Program.cs` did
   `BlockCatalog.LoadFrom(...)` / `DoctypeCatalog.LoadFrom(...)` / `AddSingleton(catalog)`.
   Replace with a guarded `CatalogInit.EnsureLoaded()` (idempotent, static) called from the
   spike's entry page `OnInitialized`. Keeps the demo's `Program.cs` spike-agnostic and runs the
   load only when the spike is actually opened (aligns with lazy loading).
4. **Rebase routes** to the `/spikes/doc-render` prefix: the entry page → `@page "/spikes/doc-render"`,
   sub-pages → `@page "/spikes/doc-render/..."`. Fix internal nav links/`NavLink`s that assumed root.
5. **Rebase static assets** to RCL convention `_content/doc-render/...`:
   - `wwwroot/css/app.css` reference → `_content/doc-render/css/app.css`.
   - `HttpClient` fetches of `sample-docs/...` → `_content/doc-render/sample-docs/...`.
   - (`AssemblyName` stays `doc-render`, so the `_content/doc-render/` base is correct.)
6. `verify/` console harness is untouched (still excluded from the RCL globs; still links the
   parser sources).

## Phase 3 — Wire the spike into the demo

1. `git mv spike/doc-render spike/hosted/doc-render` — establishes the **`spike/hosted/`
   convention** so the demo can glob hosted spikes without ever grabbing `spike/web` (a full app
   that must not be referenced). Update `verify/` paths + README/CLAUDE references to the new path.
2. Demo csproj gains the convention glob + lazy-load wiring:
   ```xml
   <ItemGroup>
     <ProjectReference Include="..\..\spike\hosted\*\*.csproj" />
   </ItemGroup>
   <ItemGroup>
     <BlazorWebAssemblyLazyLoad Include="doc-render.wasm" />
   </ItemGroup>
   <ItemGroup>
     <!-- Trimmer roots don't flow from an RCL to the host publish — declare here so the
          host build keeps ABox.Api (reached via Assembly.Load) and its embedded catalog. -->
     <TrimmerRootAssembly Include="ABox.Api" />
   </ItemGroup>
   ```
3. Add the manifest entry — the **one human line per spike**:
   ```csharp
   new("doc-render", "Doc Render", "Block-based document renderer over the server catalog.", "doc-render.wasm"),
   ```

## Phase 4 — Verify

- `dotnet build src/ABox.Morph.Demo` clean; `dotnet run` it on :5210.
- Chromium smoke (the existing probe pattern): `/spikes` index renders the card; clicking it
  navigates to `/spikes/doc-render`, the assembly lazy-loads, the catalog parses, docs render,
  **zero console errors**.
- Confirm the **base bundle didn't grow**: `doc-render.wasm` (+ its deferred deps) is absent from
  the boot manifest's eager set and only fetched on navigation (Network tab / `blazor.boot.json`).
- `dotnet run --project spike/hosted/doc-render/verify` still green (parser harness unaffected).
- `dotnet build ABox.Client.slnx` + `dotnet test` unaffected (spike is not in the solution).

## Steady-state cost of the *next* spike (the payoff)

1. Create `spike/hosted/<name>/` as an RCL (the spike itself — irreducible).
2. Its entry page: `@page "/spikes/<name>"` (convention).
3. **Demo edits — two one-liners:** a `<BlazorWebAssemblyLazyLoad Include="<name>.wasm" />` line
   and a `SpikeManifest.All` line. (Project reference is automatic via the `spike/hosted/*` glob.)
4. Deploy: **free** (rides the demo). Preview: **free** (`preview:demo` covers it).

## Known risks / wrinkles (called out, not hidden)

- **Lazy-load dep deferral.** Only assemblies listed in `BlazorWebAssemblyLazyLoad` defer. A
  spike's *unique* package deps (e.g. `Markdig`, `ABox.Api` for doc-render) also want listing, or
  they load eagerly and nudge the base bundle up. Deps *shared* with the demo (Morph, the runtime)
  stay eager — correct. Default: defer the spike assembly + its unique packages; note which per spike.
- **Trimmer roots don't flow from RCL → host.** `TrimmerRootAssembly` must live in the *demo*
  csproj (Phase 3.2), not only the spike, or the publish trim drops `ABox.Api`'s embedded catalog.
- **Static-asset base path.** RCL assets serve under `_content/<AssemblyName>/`; keep
  `AssemblyName = doc-render` so the base is `_content/doc-render/` (matches the rebased refs).
- **Catalog static-init timing.** `EnsureLoaded()` must be idempotent and run before the first
  render that reads the catalog — hence calling it from the entry page's `OnInitialized`, not a
  constructor.

## Optional automation dial (defer unless the one-liners chafe)

The plan above is the pragmatic floor. If per-spike friction ever bites, turn a dial:

- **Auto lazy-load list** — an MSBuild target derives `BlazorWebAssemblyLazyLoad` from the glob'd
  `spike/hosted/*` outputs (removes the lazy-load one-liner; deps still need thought).
- **Source-generated manifest** — a compile-time generator scans hosted spikes for a `[Spike]`
  attribute and emits `SpikeManifest.All` (removes the manifest one-liner). Compile-time, so it's
  trim-safe and does **not** force eager load — unlike a runtime reflection index. This is the only
  piece with real one-time build cost; skip until the list is actually a bottleneck.

## What this changes about previews / production

- **Production apps: 3 → 2** (`abox-app`, `abox-demo`). Spikes no longer have their own production
  URL; they live at `abox-demo`'s `/spikes/<slug>`.
- **Previews:** unchanged system, simpler usage — `preview:demo` on a PR previews the demo *and*
  every hosted spike in one URL. The per-spike `preview:spike/<name>` path is retired.
