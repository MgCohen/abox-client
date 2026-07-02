# Hosted spikes — add / remove / update guide

Throwaway prototypes ("spikes") live here and are **hosted inside `ABox.Morph.Demo`** at
`/spikes/<slug>`, lazy-loaded on navigation. A spike gets a running, shareable URL for free (it
rides the demo's Cloudflare deploy and the `preview:demo` label) — no per-spike deploy, no separate
Cloudflare project.

`doc-render` is the reference example; copy its shape when adding a new one. The design rationale
(and the roadmap for automating the last manual bits) is in
[`docs/spike-hosting-plan.md`](../../docs/spike-hosting-plan.md).

---

## How it works (read this before expanding)

Each spike is its **own Razor Class Library (RCL)** under `spike/hosted/<name>/`. It stays a
separate project on purpose: that's what lets a throwaway keep its **relaxed build**
(`TreatWarningsAsErrors=false`) and its **own dependencies** without leaking either into the demo.
The demo is just a thin **host** that aggregates them.

Four moving parts, all in `src/ABox.Morph.Demo/`:

1. **Project reference (automatic).** `ABox.Morph.Demo.csproj` globs
   `..\..\spike\hosted\*\*.csproj`, so dropping a new RCL folder under `spike/hosted/` is enough to
   compile it into the app. The `hosted/` convention is what keeps the glob from grabbing non-hosted
   apps like `spike/web`.

2. **Manifest (`Spikes/SpikeManifest.cs`).** A plain list of
   `Spike(Slug, Title, Summary, Assemblies)`. It tells the router which `.wasm` files to lazy-load for
   a slug, and (projected into `Explorations/ExplorationCatalog.cs`) supplies the spike's card on the
   root gallery. It is deliberately a hand-written string list, **not** a runtime reflection scan —
   reflecting over a spike's assembly to read its title would force that assembly to load eagerly and
   defeat the whole point of lazy loading.

3. **Lazy loading (`App.razor` + csproj).** `<BlazorWebAssemblyLazyLoad>` entries in the csproj move
   a spike's assemblies out of the eager boot set. `App.razor`'s `Router.OnNavigateAsync` sees a
   `/spikes/<slug>` path, looks up the slug in the manifest, and pulls its assemblies via
   `LazyAssemblyLoader` before the page renders. **Net effect: the demo's base download stays flat no
   matter how many spikes exist** — a spike only downloads when someone opens it.

4. **Gallery + services.** The app's root is a gallery of "explorations" — `Pages/Explore.razor`
   renders it from `ExplorationCatalog` (the Morph library + the spikes projected from `SpikeManifest`),
   loading no spike code until a card is opened. `Program.cs` registers the host services any spike may
   reuse:
   two services — `LazyAssemblyLoader` and an `HttpClient` (for a spike to fetch its own
   `_content/<slug>/…` assets) — plus the `HeadOutlet` root component (so a spike can inject scoped
   `<head>` content).

Inside a spike, the reference example (`doc-render`) shows two patterns worth copying:

- **Scoped CSS.** `Layout/MainLayout.razor` injects the spike's stylesheet via `<HeadContent>`, so it
  is present **only while a spike page is mounted**. That's why the spike's generic class names
  (`.shell`, `.nav`, …) never clash with the demo's on other pages.
- **One-time init.** Anything a spike must set up before its pages render (doc-render loads its
  catalog) goes in an idempotent method called from that `MainLayout.OnInitialized` — a spike is an
  RCL and owns no `Program.cs` of its own to hook, so it self-initialises on first render instead.

---

## Add a spike

Say the new spike is **`foo`**.

### 1. Create the RCL — `spike/hosted/foo/foo.csproj`

```xml
<Project Sdk="Microsoft.NET.Sdk.Razor">
  <PropertyGroup>
    <RootNamespace>Foo</RootNamespace>
    <AssemblyName>foo</AssemblyName>   <!-- drives _content/foo/ and the foo.wasm name -->
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <TreatWarningsAsErrors>false</TreatWarningsAsErrors>   <!-- throwaway: opt out of strictness -->
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="Microsoft.AspNetCore.Components.Web" Version="10.0.7" />
    <!-- + any packages this spike needs -->
  </ItemGroup>
  <ItemGroup>
    <!-- Morph primitives for free visuals. Do NOT reference ABox.Client.* — stay isolated. -->
    <ProjectReference Include="..\..\..\src\ABox.Morph\ABox.Morph.csproj" />
  </ItemGroup>
</Project>
```

### 2. Add an entry page — `spike/hosted/foo/Pages/Home.razor`

```razor
@page "/spikes/foo"
@namespace Foo.Pages

<h1>Hello from the foo spike</h1>
```

The route **must** start with `/spikes/foo` (the slug is the router's lazy-load trigger and prevents
collisions). Sub-pages use `/spikes/foo/<whatever>`.

For chrome + scoped CSS + one-time init, copy `doc-render`'s `Layout/MainLayout.razor` as a starting
point and add `@layout Foo.Layout.MainLayout` to your pages — but a verbatim copy needs three edits:
change `@namespace DocRender.Layout` → `@namespace Foo.Layout`; retarget the stylesheet link from
`_content/doc-render/css/app.css` → `_content/foo/css/app.css`; and create that
`spike/hosted/foo/wwwroot/css/app.css` (or drop the `<HeadContent>` block if your spike needs no CSS).
The one-time-init hook (`OnInitialized`) is only needed if your spike has setup to run before its
pages render; delete it otherwise.

### 3. Register it in the demo — **three lines**

`src/ABox.Morph.Demo/Spikes/SpikeManifest.cs` — add one entry:

```csharp
new("foo", "Foo", "One-line description for the index card.", ["foo.wasm"]),
```

`src/ABox.Morph.Demo/ABox.Morph.Demo.csproj` — defer it out of the eager bundle **and** root it so the
publish trimmer doesn't empty it (the spike's own assembly is reached by reflection via the router's
`AdditionalAssemblies`, so — like any reflection-only assembly — it must be rooted or it works in
`dotnet run` but ships broken in the deployed preview):

```xml
<BlazorWebAssemblyLazyLoad Include="foo.wasm" />
<TrimmerRootAssembly Include="foo" />
```

The project reference itself is picked up automatically by the `spike/hosted/*` glob — nothing to add
for that.

### 4. Run it

```
dotnet run --project src/ABox.Morph.Demo    # → http://localhost:5210/spikes  → open "Foo"
```

That's the whole loop. Deploy and preview are automatic.

---

## Remove a spike

1. Delete the folder: `spike/hosted/foo/`.
2. Delete its `SpikeManifest` entry.
3. Delete its `BlazorWebAssemblyLazyLoad` line(s) (and any `TrimmerRootAssembly` you added for it).

The glob stops seeing it, the index stops listing it, done. Nothing else references a spike, so
removal is always clean — that's the point of the isolation.

---

## Update a spike

Just edit files under `spike/hosted/<name>/` — every push refreshes the live preview automatically
(the `preview:demo` label deploys the demo and all its spikes together).

The **only** cross-cutting things to keep in sync when a spike changes:

- **Renamed/added an assembly it needs at load time?** Update the manifest `Assemblies` array **and**
  the `BlazorWebAssemblyLazyLoad` lines (they must name the same files) — and if the new dep is
  reached only by reflection / `Assembly.Load`, add a `TrimmerRootAssembly` for it too, or it ships
  empty on publish.
- **Changed the slug / route prefix?** Update the manifest `Slug`, the `@page` routes, and any
  internal `NavLink`s. Keep them identical.

---

## Requirements & conventions (the gotchas)

- **Route prefix = slug.** Every page routes under `/spikes/<slug>`. This is load-bearing: the router
  keys lazy-loading on the first path segment after `spikes/`.
- **`AssemblyName` = slug.** It sets both the lazy-load file name (`<slug>.wasm`) and the static-asset
  base (`_content/<slug>/…`). Keep it equal to the slug so the manifest, the csproj, and asset URLs
  all line up.
- **Manifest `Assemblies` ⇄ `BlazorWebAssemblyLazyLoad` must match.** List the spike's own assembly
  **plus every dependency unique to it** (a dep the demo/Morph don't already ship). Deps already
  shared with the host stay eager — do **not** list those, or you'd download them twice.
- **Trimmer roots for reflection-reached assemblies.** A lazy assembly reached only by reflection or
  `Assembly.Load` (not a static call) is emptied by the publish trimmer unless rooted — and this
  **always includes the spike's own assembly**, which the router discovers via `AdditionalAssemblies`
  (reflection). Add a `<TrimmerRootAssembly Include="…" />` in the **demo** csproj (roots don't flow
  from an RCL to the host's publish) for the spike and each such dep. `doc-render` roots itself +
  `ABox.Api` + `Markdig` for this reason. Without it a spike works under `dotnet run` (no trimming)
  but ships broken to the deployed preview.
- **Stay isolated.** Reference `ABox.Morph` and packages only — never `ABox.Client.*`. A spike that
  needs client code isn't a spike anymore; it's a migration.
- **Restore needs a token** if the spike uses a private `ABox.*` package (the `github-abox` feed):
  `GH_TOKEN` with `read:packages`. CI passes it; locally it's your `gh` login.

---

## Verify

- **Build:** `dotnet build src/ABox.Morph.Demo` — should be 0 warnings / 0 errors.
- **Lazy loading held:** the spike's `.wasm` must appear under `lazyAssembly` (not the eager
  `assembly`/`coreAssembly`) in the boot config — i.e. the root gallery `/` loads without fetching it, and it
  only downloads when you open the spike. (Check the Network tab, or grep the boot config embedded in
  `_framework/dotnet.js`.)
- **A spike with its own harness** (like `doc-render/verify/`) runs independently:
  `dotnet run --project spike/hosted/<name>/verify`.

---

## Expanding later

The one manual pair — the manifest entry and the lazy-load line — is the only per-spike friction
left. The plan's [automation dial](../../docs/spike-hosting-plan.md#optional-automation-dial-defer-unless-the-one-liners-chafe)
describes turning it to zero (an MSBuild-derived lazy-load list, or a source-generated manifest off a
`[Spike]` attribute). Both are compile-time, so they stay trim-safe and don't reintroduce the
eager-load problem a runtime scan would. Defer until a second or third spike makes the one-liners
actually annoying.
