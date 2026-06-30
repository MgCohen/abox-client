# Morph: Material × Style — Design Proposal

**Status:** phases 1–3 implemented (Neumorphic + Glass shipped); phase 4 optional/deferred.
**Scope:** introduce a *material* axis to Morph's surface system so the visual language
(Neumorphic, Glass, …) is separated from the concrete surface styles (Raised, Inset, Cutout, …),
with a shared token vocabulary per material and the base engine untouched.

Grounded in the current code: `MorphStyle.cs`, `Surface/MorphSurface.razor`,
`Engine/MorphShape.razor`, `Engine/TransitionDefinition.cs`, `Styles/*`, `Theme/theme.css`,
`Theme/theme.dark.css`, `ServiceCollectionExtensions.cs`.

---

## 1. Problem

Today a surface is picked from a single flat enum (`MorphStyle.cs:3-8`):

```
MorphStyle { Raised, Inset, Cutout }
```

`MorphSurface` switches that enum onto one component each, and every component hardcodes the
material into its class name — `neu-raised`, `neu-inset`, `neu-cutout`
(`MorphRaised.razor:4`, `Cutout/MorphCutout.razor:4`). So the enum value **"Raised" does not
mean "raised" — it means "neumorphic-raised."** The material axis exists, but it is *implicit
and frozen to neumorphic*.

That conflation bites the moment we add a second visual language (Glass):

- If Glass is added as flat peers (`GlassRaised`, `GlassInset`, …) the list grows as
  *materials × styles* and re-bakes the same implicitness into every new entry.
- The neumorphic depth tokens (`--morph-shadow-raised/inset`) live in the global `:root`
  (`theme.css:47-49`) as if they were universal, when they are in fact one material's formulas.
- There is no place to say "this subtree is glass" once and have the styles inside re-skin.

## 2. Goals / non-goals

**Goals**

- Make **material** a first-class axis, selectable independently of style.
- Let **each material declare which styles it offers** (a catalog, not a forced full matrix).
- Keep **Raised / Inset / Cutout as peer styles** — each a full treatment (its own component,
  CSS, transition), *not* reduced to a shared "elevation" abstraction.
- **Share a token vocabulary** within a material so its styles stay consistent and dark mode
  keeps working by token-swap only.
- Fold **enter/exit animation** — not just static styling — into the material axis. The
  *animated* form of a surface is material-specific (neu animates `--lift`; glass animates
  opacity/blur), so animation can't be captured by static tokens alone (see §7).
- **Touch nothing in the base engine** — FLIP, the phase machine, sequences, and transitions
  must keep working unchanged.
- Preserve back-compat: existing `Style="Raised"` call sites keep rendering identically.

**Non-goals**

- An "elevation" sub-axis. Explicitly rejected — see §4.
- A full orthogonal material×style matrix where every cell must exist (sparse catalog instead).
- Letting *external* consumers register new materials/styles without forking (possible later;
  see §10 — the enums stay closed for now, which is fine for first-party styles).
- Changing the animation engine, `MorphLayout`, `MorphStageBase`, or `PhaseCompletion`.

## 3. The model

Two axes, two levels — **Material → its Styles** — plus the existing **Theme** (light/dark)
axis underneath:

```
Theme     (light / dark)          ← palette; already exists (data-theme)
  └─ Material (neu / glass / …)    ← NEW: the rendering vocabulary + its style catalog
       └─ Style (raised / inset / cutout / …)   ← a concrete surface treatment
```

- **Material** = a named rendering vocabulary. It owns (a) a **token layer** that binds the
  surface vocabulary (fill, depth, edge, blur…) to concrete formulas, possibly referencing
  theme tokens; (b) **dark-mode behavior** via the theme it references; and (c) a **catalog**
  of the styles it offers.
- **Style** = a concrete surface treatment within a material — its own component + CSS +
  transition definition, exactly as `Cutout` is today. Styles are **peers**; there is no
  "elevation" tier.
- **Selection:** pick the material (by cascade or per-surface), then the style.

### Available styles per material (example catalog)

A material implements only the styles that make sense for it; names may recur across materials
but each is implemented in that material's vocabulary.

| Style    | Neumorphic | Glass | Notes |
|----------|:----------:|:-----:|-------|
| Raised   | ✅ | ✅ (floating frosted pane) | full style, not "elevation" |
| Inset    | ✅ | ⚠️ optional (recessed frosted well) | glass-inset is a weaker idiom — material may omit it |
| Cutout   | ✅ | ✅ (frosted floor — the PR-42 "Cutout · Glass") | structural; floor surface takes the material |

Resolving a (material, style) pair that isn't in the catalog throws — the same fail-loud
contract `MorphOptions.Resolve` already uses for unregistered transitions
(`MorphOptions.cs:29-31`). A material may optionally declare a *fallback* style for misses.

## 4. Why no "elevation" axis (the rejected alternative)

An earlier sketch modeled Raised/Inset as a shared, material-agnostic *elevation* layer
(`.elev-raised`/`.elev-inset` consuming a `--elev-*` token) with Cutout as a separate
"structural" thing. **We are not doing that.** Per the design call: Raised, Inset, and Cutout
are all just **styles** — peers, each free to be as rich/structural as it needs (Cutout brings
floor + ring DOM and an aperture animation; Raised is simpler — but both are full style
components, neither is privileged or demoted). The *only* shared thing is the material's token
vocabulary, which is a token layer, **not** a taxonomy level. This keeps the mental model flat
and honest: "a material offers these styles," full stop.

## 5. Token architecture

Three tiers; each resolves through the one above it. Dark mode stays a **theme-only override**
(today's "only tokens are overridden; components re-skin for free" principle from
`theme.dark.css:1-2` is preserved).

**Tier 1 — Theme (palette).** Unchanged, stays in `theme.css` / `theme.dark.css`: `--bg`,
`--surface`, `--text`, `--accent`, the `--shadow-dark/light` pair, plus any material-specific
*palette* values that must differ light vs dark (e.g. `--glass-bg`, `--glass-rim`).

**Tier 2 — Material (vocabulary).** NEW. A `.mat-{name}` class binds the **surface role
tokens** using Tier-1 tokens. This is where the neu-specific formulas move *out of* global
`:root`:

```css
/* Material: Neumorphic — today's look, just relocated from :root into .mat-neu */
.mat-neu {
  --surface-fill:  var(--surface);          /* opaque */
  --surface-blur:  0;
  --surface-rim:   none;
  --depth-raised:  4px 4px 10px var(--shadow-dark), -4px -4px 10px var(--shadow-light);
  --depth-inset:   inset 3px 3px 7px var(--shadow-dark), inset -3px -3px 7px var(--shadow-light);
}

/* Material: Glass */
.mat-glass {
  --surface-fill:  var(--glass-bg);          /* translucent, theme-defined */
  --surface-blur:  var(--glass-blur);
  --surface-rim:   inset 0 1px 0 var(--glass-rim);
  --depth-raised:  0 8px 24px rgba(0, 0, 0, 0.18);
  --depth-inset:   inset 0 2px 8px rgba(0, 0, 0, 0.22);
}
```

(`--depth-raised`/`--depth-inset` are the generalization of today's
`--morph-shadow-raised`/`--morph-shadow-inset`, `theme.css:47-49` — now material-bound rather
than global.)

**Tier 3 — Style (treatment).** Each style's CSS consumes the role tokens, so it works under
any material that binds them — and may add material-specific structure where needed
(`.mat-glass .morph-cutout { … }`):

```css
.morph-raised { background: var(--surface-fill); backdrop-filter: blur(var(--surface-blur));
                box-shadow: var(--depth-raised), var(--surface-rim); }
.morph-inset  { background: var(--surface-fill); backdrop-filter: blur(var(--surface-blur));
                box-shadow: var(--depth-inset),  var(--surface-rim); }
```

This means **dark mode for Glass is just a theme override** (`:root[data-theme="dark"]
{ --glass-bg: …; --glass-rim: …; }`) — no per-component dark CSS, exactly like neu today.

> **Scope note:** these tiers govern the **static** look. The **animated** enter/exit form of a
> surface is material-specific too (neu animates `--lift`; glass animates opacity/blur) and is
> handled in §7 — it is *not* captured by these tokens.

The Cutout precedent already validates this layering: its floor re-maps `--shadow-dark/light`
locally so nested surfaces re-skin (`cutout.css:26-44`). We are promoting that ad-hoc trick to
a named tier.

## 6. What stays untouched — and why

The base tech meets styles at three narrow seams, none of which the material axis disturbs:

1. **One host element.** Every style renders through `<MorphShape>` → a single
   `<div class="morph-item …">` (`MorphShape.razor:3`). The FLIP engine (`MorphLayout`) and the
   phase machine (`MorphStageBase`) operate only on `.morph-item` / `[data-morph-key]`
   geometry. They never read the material or style. → **FLIP, enter/exit, stagger work for any
   material for free.**
2. **Timing is injected data.** `TransitionDefinition.Vars` emits `--enter-dur`, `--exit-dur`,
   `--exit-ease`, … onto the host (`TransitionDefinition.cs:14-18`); style CSS consumes them.
   → material changes nothing here.
3. **Appearance is CSS.** The *static* look is token-driven (§5); the *animated* enter/exit
   form is material-specific and lives in the material's per-style CSS (§7c). Either way it is
   downstream of the host — the engine never reads it.

The material axis adds exactly one thing to the host: a `mat-{name}` class (and the cascade
that supplies it). That is purely additive to `MorphShape`'s class string.

## 7. Animation & transitions across the axes

A surface's motion has **three independent parts**. Only one is material-specific — which is
exactly why the engine stays untouched, but also why animation must be folded into the material
axis explicitly rather than assumed to be covered by the §5 tokens.

**(a) Geometry / FLIP — axis-blind.** `MorphLayout` transforms `.morph-item` boxes
(FIRST→LAST); it reads neither material nor style. Survivors glide identically regardless of
material. Nothing to do.

**(b) Choreography / timing — shared, carried by `TransitionDefinition`.** The per-item delay,
depth stagger, scatter, content-reveal lead/trail, durations and eases are CSS vars emitted
onto the host (`--enter-dur`, `--exit-dur`, `--morph-delay`, `--content-lead/-trail`,
`--*-ease`), with the delay formula and the generic content keyframes living in `engine.css`
(`engine.css:13-21,32-42`). All shared, all material-blind. `TransitionDefinition` stays the
per-**style** carrier — Raised's 440/500ms ≠ Cutout's 700/1100ms because the *shape's* motion
differs (`RaisedStyle.cs:9-14`, `CutoutStyle.cs:9-12`) — optionally material-overridable (§7.1).

**(c) The surface's own enter/exit keyframes — material × style specific.** This is the part
the §5 token tiers do **not** capture. Today `raise-in`/`raise-out` animate `--lift`
(`raised.css:8-20`) and the neumorphic shadow is `f(--lift)` (`raised.css:3-5`), so *"raising"
is the neu shadow growing* — **`--lift` is a neumorphic concept.** Glass has no neu shadow to
grow; a glass surface enters by animating **opacity + `backdrop-filter` blur + a small
translate/scale + the rim**, not `--lift`. So the enter/exit/flatten/rise keyframes are **owned
by the (material, style) cell**, exactly like the static look: `Styles/Raised/raised.css` is
really *neumorphic*-raised, and Glass ships its own `mat-glass`-scoped raised keyframes.

> Refinement to §5/§6: a surface's **static** look is role-token-driven and largely
> material-neutral, but its **animated** form is material-specific and lives in the material's
> per-style CSS. That is consistent with §3 — the (material, style) cell owns both its look and
> its motion; what's shared is choreography (b) and geometry (a).

**Triggering convention extends cleanly — no new mechanism.** Styles hook the phase selectors
`.morph-stage[data-phase="enter"] .{surface}` and `.morph-item-enter .{surface}`
(`raised.css:34-52,73-81`). Material scoping just adds a class:
`.morph-stage[data-phase="enter"] .mat-glass .morph-raised { animation: glass-in … }`, still
consuming the shared `--enter-dur` / `--morph-delay` vars. Stage transitions and per-item
layout transitions both keep working.

**Reduced-motion is per cell — keep the discipline.** Every current style ends with a
`@media (prefers-reduced-motion: reduce) { … animation: none !important }` guard
(`raised.css:93-102`, `cutout.css:171-180`). Each new (material, style) **must** carry the same
guard. (The animation-libraries research found that *none* of the off-the-shelf Blazor
animation libs implement reduced-motion at all — Morph's discipline here is a differentiator
worth preserving, not dropping during the refactor.)

### 7.1 Per-material timing override
Default: timing resolves by **style**. A material may override a style's tempo by registering
under a composite key `"{material}/{style}"`; `Resolve` falls back style → default. Most
materials reuse the style tempo.

### 7.2 Known limitation — morphing *between* materials
FLIP animates **geometry** and the phase machine animates **enter/exit**, but neither animates
an *appearance cross-fade*. So a surviving surface that changes material across a stage swap
(neu-raised → glass-raised on the same key) re-skins by **snapping**, not by tweening
blur/opacity. Treat material as a fixed property of a surface for a given screen; animated
material-to-material morphs are out of scope here (they'd need an appearance cross-fade layer
the engine doesn't have).

### 7.3 Per-screen overrides (`MorphSequence`) — orthogonal and material-blind
Morph already ships a per-screen override: **`MorphSequence`** scripts a single screen's
enter/exit **order/cadence** (background → header → cards) by cascading a `MorphTimeline` that
emits `--seq-enter`/`--seq-exit` onto tagged shapes, replacing the default depth-delay formula
(`engine.css:13-21`; `Sequence/MorphSequence.razor`). It overrides **choreography** — part (b)
above — which is shared and material-blind. Therefore:

- It keeps working **unchanged** under any material; a material/style never needs to know it
  exists (a shape with no `Step` just keeps the default morph).
- **Material, Style, and Sequence compose** as three orthogonal choices: pick the material
  (look + animation vocabulary), pick the style per surface, and optionally script the order
  with `MorphSequence`.

What `MorphSequence` does **not** override: the `TransitionDefinition` (durations/eases/
appearance) or the material — it *reorders*, it doesn't *redefine*. So the full resolution
picture in the material × style world is:

| Choice | What it sets | Resolution |
|---|---|---|
| **Material** | look + animation vocabulary | param → `MorphMaterial` cascade → default Neumorphic |
| **Style** | the surface treatment | `MorphSurface.Style` |
| **Transition def** | durations, eases, stagger | style default → per-material override (§7.1) |
| **Sequence** | per-screen enter/exit order/cadence | opt-in `MorphSequence` + `Step` |

> **Future extension (out of scope).** Swapping the **`TransitionDefinition` itself** per screen
> (e.g. "this screen enters slower / with a different easing") is *not* a current feature —
> today a transition resolves only by style name (`Options.Resolve(<X>Style.Name)`), globally.
> If wanted, it would slot in as one more **resolution source** for the transition def — a
> `Transition`/tempo override param on `MorphStage`/`MorphSurface` that beats the resolved name.
> Worth designing so the per-material key (§7.1) and a future per-screen override share **one**
> resolver (e.g. precedence: per-instance override → per-material → style default) rather than
> accreting ad-hoc lookups.

## 8. API design

### Enums + registry (consistent with today's pattern)

```csharp
public enum MorphMaterial { Neumorphic, Glass }     // NEW
public enum MorphStyle    { Raised, Inset, Cutout }  // unchanged values
```

Enums give ergonomics; a registry underneath (the existing `TransitionDefinition` registry,
extended) holds the catalog and validates (material, style) pairs at resolve time — same
fail-loud contract as `MorphOptions.Resolve` (`MorphOptions.cs:25-32`).

### Per-surface

```razor
<MorphSurface Material="MorphMaterial.Glass" Style="MorphStyle.Raised">…</MorphSurface>
```

`MorphSurface` keeps switching on `Style` to choose the structural component
(`MorphRaised`/`MorphInset`/`MorphCutout` — unchanged, material-neutral); the material is
applied as the `mat-{name}` class + token context, not as a second switch. This avoids a 2-D
component matrix. A (material, style) that needs bespoke structure (e.g. a glass cutout floor)
is handled by material-specific CSS overrides, or — only if truly necessary — a material-specific
component registered in the catalog.

### Material as a cascade (the "pick material, then type" ergonomic)

```razor
<MorphMaterial Value="MorphMaterial.Glass">   @* outer: material context *@
    <MorphSurface Style="MorphStyle.Raised">…</MorphSurface>   @* inner: pick style *@
    <MorphSurface Style="MorphStyle.Cutout">…</MorphSurface>
</MorphMaterial>
```

`MorphMaterial` cascades like `MorphStageContext` / `MorphTimeline` already do
(`MorphShape.razor:10-14`). `MorphSurface.Material` resolves: explicit param → cascade →
default `Neumorphic`. So a whole panel goes glass with one wrapper, individual surfaces still
pick their style, and any surface can override the material locally.

### Registration

A material owns its style/transition registrations:

```csharp
services.AddMorph(m => m
    .AddMaterial(NeumorphicMaterial.Instance)   // registers neu + raised/inset/cutout
    .AddMaterial(GlassMaterial.Instance));        // registers glass + its catalog
```

`AddMorph` today calls `AddRaised().AddInset().AddCutout()`
(`ServiceCollectionExtensions.cs:7-12`); those move under `NeumorphicMaterial` so the grouping
is explicit. Back-compat shim: `AddMorph()` with no args registers the Neumorphic material by
default.

### Back-compat

`Style="Raised"` with no material resolves to `Neumorphic` → renders `neu`/`morph-raised`
identically to today. No call-site churn required; the material axis is opt-in.

## 9. Project / file structure

```
src/ABox.Morph/
  Material/
    MorphMaterial.cs            // enum
    MorphMaterialScope.razor    // <MorphMaterial Value=…> cascade provider
    NeumorphicMaterial.cs       // catalog + AddMaterial registration
    GlassMaterial.cs            // catalog + registration
    mat-neu.css                 // Tier-2 token bindings (relocated from theme.css :root)
    mat-glass.css               // Tier-2 token bindings
  Styles/
    Raised/  MorphRaised.razor · raised.css · RaisedStyle.cs   // material-neutral (role tokens)
    Inset/   …
    Cutout/  …  (+ .mat-glass .morph-cutout overrides for the frosted floor)
  Theme/
    theme.css        // palette + glass palette tokens (--glass-bg/-blur/-rim) light
    theme.dark.css   // dark overrides incl. glass palette
```

The concat-bundle target globs `**/*.css` (`ABox.Morph.csproj`), so new files ship
automatically — location is organizational only.

## 10. Tradeoffs & risks (honest)

- **Sparse catalog, not a full matrix.** Some (material, style) cells are weak (glass-inset).
  The catalog model lets a material omit them; don't force-fill. Resolve throws on a real miss.
- **Glass needs a backdrop.** `backdrop-filter: blur()` blurs what's *behind* the surface, so
  Glass reads as glass only over texture (a Cutout floor, a gradient, an image) — over flat
  `--bg` it's a faint tint. Design consideration, not a blocker; pairs naturally with Cutout.
- **`backdrop-filter` perf + platform.** GPU-expensive, worst when animated during a FLIP.
  Mitigate by keeping blur modest or dropping it during the transition. Windows WebView2 is
  fine; verify low-end Android in the MAUI head (the Playwright/MAUI probes can check).
- **Migration churn is one-time and mechanical.** Moving `--morph-shadow-*` and `--surface`
  fill from `:root` into `.mat-neu`, and adding `mat-neu` to the host. Low risk; the visual
  output for existing call sites must be byte-for-byte unchanged (snapshot via the
  `morph-layout.spec.mjs` visual baseline).
- **Closed enums.** `MorphMaterial`/`MorphStyle` stay closed (consumers can't add a material
  without forking). Acceptable: these are first-party visual languages. An open registry-only
  path is a later option if external extension is ever wanted (ties to the extensibility note
  in `morph-implementation-audit.md`).

## 11. Migration plan (phased, each independently shippable)

> **Implementation status.** Phases 1–3 are done. The catalog/registration landed in phase 3
> (not phase 2): a material declares the styles it offers via `MaterialCatalogEntry`, registered
> with `AddMaterial` (`AddMorph` wires both first-party materials); `MorphOptions.EnsureStyle`
> validates each (material, style) pair fail-loud at render, asserted in the style components
> (`MorphRaised/Inset/Cutout`). Material *resolution* (param → cascade → default) also moved into
> those components, leaving `MorphShape` a pure host that only stamps the resolved `mat-{name}`
> class. Glass offers Raised + Cutout, not Inset.

1. **Extract the material layer (no behavior change).** Introduce `.mat-neu`, move the
   neu-specific *static* tokens from `theme.css :root` into it, add `mat-neu` to the host via
   `MorphShape`, and have `raised.css`/`inset.css`/`cutout.css` read the role tokens for their
   **rest** appearance. **Keep each style's existing keyframes as-is** — neu's `--lift`-driven
   shadow animation (`raised.css:3-20`) and Cutout's aperture stay exactly as they are; only the
   *static binding* relocates, not the motion. Verify the `morph-layout.spec.mjs` visual
   baseline is byte-for-byte unchanged. **Pure refactor — neumorphic only.**
2. **Add the material axis API.** `MorphMaterial` enum, `MorphMaterialScope` cascade, the
   `Material` param on `MorphSurface`, the catalog/registration, back-compat default. Still
   only neumorphic registered. No visual change.
3. **Add the Glass material.** `GlassMaterial` + `mat-glass.css` + glass palette tokens
   (light/dark) + the catalog (Raised/Cutout, Inset optional), lifting the PR-42 glass CSS.
   Add a glass sample (incl. glass-on-cutout + a reduced-motion check) to the demo gallery.
4. **(Optional) Per-material transition overrides** if Glass wants a different tempo.

## 12. Open questions

- **Catalog miss policy — RESOLVED: hard throw.** `MorphOptions.EnsureStyle` throws on a
  (material, style) pair the material does not offer — the same fail-loud contract as
  `Resolve`. No per-material fallback for now (a silent fallback hides authoring mistakes; the
  failure message names both the material and the style). A fallback could be added later as an
  optional field on `MaterialCatalogEntry` if a real need appears.
- **Glass during FLIP — RESOLVED: keep `backdrop-filter` live.** FLIP transforms only *survivors*
  (never entrants) and only *entrants* ramp blur (via `glass-in`/`glass-out`), so blur is never
  animated together with a FLIP transform on the same element — the expensive case is structurally
  avoided. If low-end Android janks in the MAUI head, swap the blur ramp in the glass keyframes for
  a flat translucent fill during the transition frames (a localized change to `mat-glass.css`,
  noted there). No engine change needed either way.
- Does `MorphStyle` stay a single enum with runtime catalog validation, or move to a
  registry-only string identity (more extensible, less type-safe in Razor)? *(Still open — enums
  retained for now; the catalog already validates at runtime.)*
- Should `MorphMaterial` participate in the `MorphSequence` storyboard at all, or is it purely
  visual? *(Still open; current implementation keeps it purely visual — timing stays on the
  style/transition axis, and a glass surface honours `Step`/`--seq-*` exactly like a neu one.)*
