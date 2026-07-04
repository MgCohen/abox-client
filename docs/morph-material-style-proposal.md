# Morph: Material × Style — Design Proposal

> **Superseded.** The shared `MorphStyle` enum + `(material×style)` catalog described here were later reversed in favor of per-material style tokens. See `morph-per-material-styles-plan.md`. Kept as the historical design record.

**Status:** phases 1–3 + steps 4–5 shipped (Neumorphic + Glass). The **(material, style) cell** is
the canonical unit (§5.1) and the code matches it: each cell is its own class (`.neu-raised`,
`.glass-raised`, …), no compound-selector piggybacking. A material may also override a style's tempo
(step 5, §7.1) — the demo shows it on glass-raised. The whole proposal is now implemented.
**Scope:** introduce a *material* axis to Morph's surface system so the visual language
(Neumorphic, Glass, …) is separated from the concrete surface styles (Raised, Inset, Cutout, …),
with a shared token vocabulary per material and the base engine untouched.

Grounded in the current code: `MorphStyle.cs`, `Surface/MorphSurface.razor`,
`Engine/MorphShape.razor`, `Engine/TransitionDefinition.cs`, `Styles/*`, `Theme/theme.css`,
`Theme/theme.dark.css`, `ServiceCollectionExtensions.cs`.

---

## Where this stands — read first

*This section is the durable state map: read it cold and you know what exists, what's canonical, and
what's left. The numbered sections below are the design rationale.*

**What it is.** Morph surfaces have two orthogonal axes: a **material** (the rendering vocabulary —
look + motion: Neumorphic, Glass) and a **style** (the surface treatment — Raised, Inset, Cutout),
under the existing **theme** (light/dark). You pick a material (cascade or per-surface) and a style;
the pair resolves to an implementation. The animation engine (FLIP + phase machine) is **material-
and style-blind** — it only reads `.morph-item` geometry — so adding a material touches no engine code.

**The canonical model (§5.1 — the load-bearing decision).** The unit of implementation is the
**(material, style) cell**, *not* the style. A style *name* ("raised") is shared API — a label and a
catalog/registry key, not load-bearing at the logic level and not a shared implementation.
`neu-raised` and `glass-raised` are *different* implementations that recur in name only; they are
peers and never reference each other. A material exposes an **opt-in** token vocabulary its cells may
consume (`--surface-fill`, …); nothing is forced into a neutral shared class.

**What's shipped (phases 1–3) and where it lives:**

| Concept | Code | Status |
|---|---|---|
| Material enum (the names) | `Material/MorphMaterial.cs` → `{Neumorphic, Glass}` + `CssClass()` | ✅ |
| Material cascade | `Material/MorphMaterialScope.razor` | ✅ |
| Catalog (offered styles) + fail-loud | `Material/MaterialCatalogEntry.cs`, `Neumorphic/GlassMaterial.cs`, `MorphOptions.EnsureStyle` | ✅ |
| Resolution (param → cascade → default) + validation | in `MorphRaised/Inset/Cutout` (`OnParametersSet`) | ✅ |
| Host stamps cell class (`{mat}-{style}`) + `.mat-{name}` token class | `Engine/MorphShape.razor`, style components via `MorphMaterial.CellClass` | ✅ |
| Tier-2 role tokens (`--surface-fill`, `--surface-blur`) | `Material/mat-neu.css`, `Material/mat-glass.css` | ✅ |
| Neu cells (look + `--lift` motion) | `Styles/{Raised,Inset,Cutout}/*.css` (`.neu-*`) | ✅ |
| Glass cells (blur/opacity motion), peers of neu | `Material/mat-glass.css` (`.glass-raised`, `.glass-cutout`) | ✅ |
| Cutout neutral structure (box + aperture motion) | `Styles/Cutout/cutout.css` (`.morph-cutout`) | ✅ |
| Per-material tempo override (§7.1) | `MorphOptions.Resolve(material, style)`, `AddMaterialTransition`, `MorphMaterial.TransitionKey` | ✅ |
| Glass palette tokens (light/dark) | `Theme/theme.css`, `Theme/theme.dark.css` (`--glass-*`) | ✅ |
| Registration | `ServiceCollectionExtensions.AddMorph` (wires neu + glass) | ✅ |
| Demo | `ABox.Morph.Demo/Pages/Glass.razor`, `Pages/Styles.razor` (catalog matrix + reduced-motion note) | ✅ |
| Tests | `tests/ABox.Morph.Tests/MorphMaterialTests.cs` (CssClass + CellClass + catalog) | ✅ |

**Doc and code now agree.** The earlier transitional gap — glass implemented as compound
`.mat-glass.neu-raised` overrides piggybacking on the neu cell's class — is closed. Each (material,
style) pair is its own class, stamped by the style component from the resolved pair via
`MorphMaterial.CellClass(style)` (`{prefix}-{style}`). `.glass-raised` and `.neu-raised` are disjoint
peers: a surface is only ever one of them, so they never collide on specificity (no `!important`, no
bundle-order dependence). The one asymmetry is **cutout**: its aperture motion is the *style's*
material-neutral signature, so it lives once on a neutral `.morph-cutout` structural class (stamped
alongside the cell), and each cell only re-skins the floor/ring — see §9.

**What's left:** nothing required — the proposal is fully implemented. Step 5 (per-material tempo,
§7.1) shipped: `MorphOptions.Resolve(material, style)` prefers a `TransitionDefinition` registered
under the composite `{prefix}/{style}` key (via `AddMaterialTransition`) and falls back to the style
default; the demo registers a glass-raised override (slower, calm ease-out). Open-ended extras remain
*possible* but unscoped: a third material, more styles, the per-instance tempo override sketched in §7
(precedence: per-instance → per-material → style default — the resolver is shaped for it).

**Already fixed from the layering review** (so we don't re-litigate): **M1** — glass owns its motion
across all five engine phases (it was snapping in on the async-load `Rising` route); **M2** — the
`.neu-*` naming / cross-material coupling is dissolved: glass is now `.glass-*` peers, not overrides
of neu; **N1** — the style layer no longer falls back to the Tier-1 `--surface` palette token; **L1**
— the role-token seam now carries `--surface-blur` as well as `--surface-fill` (each read by both
glass cells); **L2** — the demo's Styles tab documents the per-cell reduced-motion guard.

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
- **Style** = a surface treatment named for the user (raised / inset / cutout). The *name* is
  shared API; the *implementation* is the (material, style) **cell** — its own CSS + motion, in
  that material's vocabulary (see §5.1, the load-bearing decision). One dispatch component and one
  default transition are shared *per style* across materials; the look/motion are *per cell*.
  Styles are **peers**; there is no "elevation" tier.
- **Selection:** pick the material (by cascade or per-surface), then the style; the pair resolves
  to a cell.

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
(`MorphOptions.cs:29-31`). No silent fallback (§12): a miss is an authoring mistake, and the
throw names both the material and the style.

## 4. Why no "elevation" axis (the rejected alternative)

An earlier sketch modeled Raised/Inset as a shared, material-agnostic *elevation* layer
(`.elev-raised`/`.elev-inset` consuming a `--elev-*` token) with Cutout as a separate
"structural" thing. **We are not doing that.** Per the design call: Raised, Inset, and Cutout
are all just **styles** — peers, each free to be as rich/structural as it needs (Cutout brings
floor + ring DOM and an aperture animation; Raised is simpler — but both are full style
components, neither is privileged or demoted). The *only* shared thing is the material's token
vocabulary, which is a token layer, **not** a taxonomy level. This keeps the mental model flat
and honest: "a material offers these styles," full stop.

## 5. The unit of implementation, and the token tiers

Two ideas, kept separate — this is the load-bearing decision of the whole design.

### 5.1 The (material, style) cell is the unit — not the style

A style **name** (raised, inset, cutout) is *shared API*: a human-facing label and a registry
key, nothing more. The literal string is not load-bearing at the logic level — it is a join key
into the catalog and the transition registry (`Resolve("raised")`, `EnsureStyle(mat, "raised")`),
and cognitive shorthand for humans; rename it to `"banana"` and, consistently applied, the logic
is unchanged. It is **not** the CSS class and carries no shared implementation.

The **implementation** is the *(material, style) cell*. "Raised" under Neumorphic and "raised"
under Glass are **different** — different fill, different depth, different motion — and live in
different CSS, under different classes. They recur in *name* only, exactly as §3 says ("names may
recur across materials but each is implemented in that material's vocabulary"). Selecting
`Style="Raised"` + `Material="Glass"` resolves to the **glass-raised** cell; same name, different
material, the whole treatment swaps. The cells are **peers**, keyed by the pair; neither is
privileged and neither references the other.

> This deliberately **rejects** a single material-neutral `.morph-raised` skinned by every
> material (an earlier sketch of this section). That model assumes glass-raised is "neu-raised
> repainted" — false: they are genuinely different implementations. Forcing a shared neutral class
> creates exactly the cross-material coupling we want to avoid (the glass cell having to override
> the neu cell's class). Cells own their look and motion; what they share is **opt-in** (§5.3) and
> the engine seams (§6), not a class.

### 5.2 Catalog = the set of cells that exist

Because the cell is the unit, the **catalog** is just the set of (material, style) pairs that have
an implementation — a sparse grid, not a full matrix. `MorphOptions.EnsureStyle(material, style)`
is the validity check on that set: it throws on a pair no material offers (glass + inset), the
same fail-loud contract as `Resolve`. The Styles demo tab renders this grid directly, so an empty
cell on screen *is* a `EnsureStyle` throw made visible.

### 5.3 The token tiers (opt-in shared vocabulary)

A cell may be cheap (lean on tokens its material exposes) or fully custom (its own everything).
The tiers exist so cells *can* share — not so they *must*. Dark mode stays a **theme-only
override** (today's "only tokens are overridden; components re-skin for free" principle,
`theme.dark.css:1-2`).

**Tier 1 — Theme (palette).** Unchanged: `--bg`, `--surface`, `--text`, `--accent`, the
`--shadow-dark/light` pair, plus any material *palette* values that differ light vs dark
(e.g. `--glass-fill`, `--glass-rim`).

**Tier 2 — Material vocabulary.** A `.mat-{name}` class binds **role tokens** from Tier-1 — the
vocabulary a material offers its cells. The one role token both first-party materials bind today is
`--surface-fill`; a material may expose more (`--surface-blur`, depth tokens, …) as its cells find
useful. A cell consumes what it needs and ignores the rest:

```css
.mat-neu   { --surface-fill: var(--surface); }       /* opaque */
.mat-glass { --surface-fill: var(--glass-fill); }     /* translucent, theme-defined */
```

Because the binding lives here, **dark mode for any material is just a theme override** of its
`--*` palette values — no per-component dark CSS.

**Tier 3 — The cell (the implementation).** Each cell is its own CSS, under its own class, living
with its material. Peers, never referencing each other:

```css
/* cell (neu, raised) — neumorphic vocabulary: animated --lift bevel */
.neu-raised   { background: var(--surface-fill); box-shadow: /* f(--lift) bevel */; }

/* cell (glass, raised) — glass vocabulary: backdrop blur + rim. A peer, NOT an override of neu */
.glass-raised { background: var(--surface-fill);
                backdrop-filter: blur(var(--glass-blur));
                box-shadow: var(--glass-depth), inset 0 1px 0 var(--glass-rim); }
```

The host carries **both** a `.mat-{name}` class (Tier-2 tokens) and the cell's own class (Tier-3
impl), both stamped from the resolved (material, style) pair (§6).

> **Scope note:** these tiers govern the **static** look; the **animated** enter/exit form is part
> of the cell too (neu animates `--lift`, glass animates opacity/blur) and is covered in §7.

The Cutout precedent already validated cell-local treatment: its floor re-maps `--shadow-dark/light`
locally so nested surfaces re-skin (`cutout.css:26-44`). We generalize that: every cell owns its
look and motion, sharing only what it opts into.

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
3. **Appearance is CSS.** The look and motion are owned by the (material, style) cell (§5.3, §7c)
   — its own class + CSS. Either way it is downstream of the host; the engine never reads it.

The material axis adds two things to the host's class string, both inert to the engine: the
`.mat-{name}` token class (Tier-2), and the per-(material, style) **cell** class (`neu-raised` vs
`glass-raised`) chosen from the resolved pair. Both are purely additive to `MorphShape`'s class
string — FLIP and the phase machine read neither. (Resolution of the pair — explicit param →
cascade → default — happens in the style component above the host; see §8.)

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

> Consistent with §5.1: the (material, style) **cell** owns *both* its static look and its
> motion — they live together in the cell's CSS. What's shared across cells is only choreography
> (b) and geometry (a), plus whatever Tier-2 tokens the cell opts into. There is no "shared static
> look, material-specific motion" split — the cell is the unit for both.

**Triggering convention extends cleanly — no new mechanism.** A cell hooks the phase selectors on
its own class: `.morph-stage[data-phase="enter"] .glass-raised { animation: glass-in … }` and
`.morph-item-enter .glass-raised`, mirroring `.neu-raised`'s rules and consuming the same shared
`--enter-dur` / `--morph-delay` vars. Because each cell has its own class, its phase rules stand
alone — no compound `.mat-x.neu-y` override piggybacking on another cell. Stage transitions and
per-item layout transitions both keep working. **Every phase the engine drives must be covered**
(`exit`, `flatten`, `pre`, `enter`, `rise` — a fresh entrant can arrive via `enter` *or* `rise`),
or the cell falls back to no motion on the uncovered route.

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

The enum is the *name* (shared API + key, §5.1), not the implementation. A catalog underneath
(material → the styles it offers) validates the (material, style) pair at render — same fail-loud
contract as `MorphOptions.Resolve`. The enum stays closed for first-party use (§10); the catalog
is the extensible part.

### Per-surface

```razor
<MorphSurface Material="MorphMaterial.Glass" Style="MorphStyle.Raised">…</MorphSurface>
```

`MorphSurface` switches on `Style` to pick the structural component
(`MorphRaised`/`MorphInset`/`MorphCutout`) — **one component per style, shared across materials**,
so there is no 2-D component matrix. The component then resolves the material and stamps the
**cell class** for the pair (`neu-raised` → `glass-raised`) onto the host, plus the `.mat-{name}`
token class. The 2-D-ness lives only in CSS (one cell stylesheet per offered pair) and in the
catalog — sparse, fail-loud — not in components. A cell that needs bespoke *structure* (a glass
cutout floor) gets it in that cell's own CSS; only if a pair needs different *DOM* would a
material-specific component be warranted (none so far).

### Material as a cascade (the "pick material, then type" ergonomic)

```razor
<MorphMaterialScope Value="MorphMaterial.Glass">   @* outer: material context *@
    <MorphSurface Style="MorphStyle.Raised">…</MorphSurface>   @* inner: pick style *@
    <MorphSurface Style="MorphStyle.Cutout">…</MorphSurface>
</MorphMaterialScope>
```

`MorphMaterialScope` cascades like `MorphStageContext` / `MorphTimeline` already do. Resolution
(explicit `Material` param → cascade → default `Neumorphic`) lives in the style components
(`MorphRaised`/`MorphInset`/`MorphCutout`), beside the per-style transition resolution they
already do; `MorphShape` is handed the resolved pair and only stamps the classes. So a whole panel
goes glass with one wrapper, individual surfaces still pick their style, and any surface can
override the material locally.

### Registration

`AddMorph` wires both first-party materials; a material's catalog declares the styles it offers:

```csharp
services.AddMorph();   // = AddRaised().AddInset().AddCutout().AddNeumorphic().AddGlass().Configure…

// where each material contributes a MaterialCatalogEntry:
public static readonly MaterialCatalogEntry Catalog =
    new(MorphMaterial.Glass, new[] { RaisedStyle.Name, CutoutStyle.Name });   // no inset
```

`AddMaterial(entry)` registers the catalog entry as a DI singleton; `MorphOptions` collects them
and `EnsureStyle` validates against the set. (The style *transition* registrations — `AddRaised`
etc. — stay per-style; a material may override tempo per §7.1.)

### Back-compat

`Style="Raised"` with no material resolves to `Neumorphic` → the `neu-raised` cell, identical to
today. No call-site churn required; the material axis is opt-in.

## 9. Project / file structure

Cells live **with their material** — the implementation of `(glass, raised)` belongs to Glass,
not to a shared Raised folder. Styles keep only what is genuinely shared per style: the dispatch
component and the default transition (name + tempo), no look.

```
src/ABox.Morph/
  Material/
    MorphMaterial.cs            // enum (the names)
    MorphMaterialScope.razor    // <MorphMaterialScope Value=…> cascade provider
    MaterialCatalogEntry.cs     // (material, offered styles) record
    Neumorphic/
      NeumorphicMaterial.cs     // catalog + AddNeumorphic
      mat-neu.css               // Tier-2 token bindings (--surface-fill)
      neu-raised.css · neu-inset.css · neu-cutout.css   // the neu cells (look + --lift motion)
    Glass/
      GlassMaterial.cs          // catalog (raised, cutout) + AddGlass
      mat-glass.css             // Tier-2 token bindings (--surface-fill)
      glass-raised.css · glass-cutout.css               // the glass cells (look + blur/opacity motion)
  Styles/
    Raised/  MorphRaised.razor · RaisedStyle.cs   // dispatch + default transition; no look CSS
    Inset/   MorphInset.razor  · InsetStyle.cs
    Cutout/  MorphCutout.razor · CutoutStyle.cs
  Theme/
    theme.css        // palette + glass palette tokens (--glass-fill/-blur/-rim) light
    theme.dark.css   // dark overrides incl. glass palette
```

The concat-bundle target globs `**/*.css` (`ABox.Morph.csproj`), so location is purely
organizational — the bundle is the same bytes wherever a `.css` sits. The layout above is the
*target* grouping; the shipped code keeps the cells where they were authored rather than relocating
them (no behavior benefit, and the bundle doesn't care): the **neu cells** stay co-located with their
style components (`Styles/Raised/raised.css`, etc.) and the **glass cells** live together in
`Material/mat-glass.css` (`.glass-raised`, `.glass-cutout`). What step 4 *did* change is the model,
not the filenames: the classes are decoupled peers (`.glass-*` no longer overrides `.neu-*`), and
the cutout's neutral structure (box + aperture motion) sits on `.morph-cutout` in
`Styles/Cutout/cutout.css`, with each cell re-skinning only the floor/ring. Moving files into the
per-material folders above is an optional later tidy, not a correctness step.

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
- **Cells can duplicate (the M3 cost).** Because each (material, style) cell is its own
  implementation (§5.1), "neu-raised" and "glass-raised" may repeat structure. This is *honest*
  duplication of two genuinely different treatments — not a DRY violation to factor away into a
  forced shared class, which is exactly the false-sharing the cell model rejects. The common parts
  that *should* be shared already are: the engine seams (§6), the choreography vars (§7b), and any
  Tier-2 role tokens a cell opts into (§5.3). If two cells ever truly converge, they can share a
  helper class by choice — never by mandate.

## 11. Migration plan (phased, each independently shippable)

> **Implementation status.** Phases 1–3 are done. The catalog/registration landed in phase 3
> (not phase 2): a material declares the styles it offers via `MaterialCatalogEntry`, registered
> with `AddMaterial` (`AddMorph` wires both first-party materials); `MorphOptions.EnsureStyle`
> validates each (material, style) pair fail-loud at render, asserted in the style components
> (`MorphRaised/Inset/Cutout`). Material *resolution* (param → cascade → default) also moved into
> those components, leaving `MorphShape` a host that stamps the resolved classes. Glass offers
> Raised + Cutout, not Inset.
>
> **Model note.** §5 makes the **(material, style) cell** the canonical unit (§5.1), replacing the
> earlier "neutral `.morph-raised` skinned by token swap" sketch. Step 4 (now shipped) brought the
> code to that model: glass is independent cell classes (`.glass-raised`, `.glass-cutout`), no
> compound `.mat-glass.neu-*` piggybacking, no cross-material coupling.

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
   Add a glass sample (incl. glass-on-cutout) + the Styles catalog tab to the demo.
4. **Decouple cells to the canonical model (§5.1) — DONE.** Each (material, style) is its own class:
   glass is `.glass-raised` / `.glass-cutout`, disjoint peers of `.neu-*`, no compound overrides. The
   style component stamps the cell class from the resolved pair via `MorphMaterial.CellClass(style)`
   (`{prefix}-{style}`). **Cutout asymmetry:** its aperture motion is the style's material-neutral
   signature, so it moved onto a neutral `.morph-cutout` structural class (box + the floor/ring
   aperture + content reveal + reduced-motion guard), stamped alongside the cell; each cell
   (`.neu-cutout`, `.glass-cutout`) re-skins only the floor surface and ring bevel. Raised/Inset have
   no shared structure, so their cells fully own their motion (glass-raised restates its
   content-reveal trigger — the documented peer-model duplication, §10). Folded in: **L1** — the
   Tier-2 seam now binds `--surface-blur` as well as `--surface-fill`, each read by both glass cells
   (a value is tokenized when ≥2 cells read it; single-consumer glass inputs stay palette-direct,
   §5.3); **L2** — the Styles tab documents the per-cell reduced-motion guard. Verified: the rendered
   output is byte-for-byte identical before/after (Playwright stills on `/styles` light+dark and
   `/glass`), and a motion probe confirms the aperture + material-swap transitions fire and settle
   clean. *Consumers left as-is:* the demo's `<img class="thumb neu-raised/neu-inset">` thumbnails
   keep using the neu cell as a deliberate static skin (those classes survive unchanged; the dormant
   animation triggers never fire without a stage/layout ancestor), so no consumer churn was needed.
5. **Per-material transition overrides (§7.1) — DONE.** A material may give a style a different tempo
   by registering a `TransitionDefinition` under the composite `{prefix}/{style}` key — ergonomically
   via `AddMaterialTransition(material, transition)` (re-keys the style transition). Resolution moved
   from `Resolve(style)` to `Resolve(material, style)` in the style components: per-material override
   → style default, fail-loud if neither. Default behavior is unchanged (no overrides registered → the
   common path falls straight through to the style default, so timing stayed identical). The demo opts
   in with a glass-raised override (enters at 660ms with a calm ease-out vs neu's springy 500ms);
   verified live — `.glass-raised` reads `--enter-dur:660ms`, `.neu-raised` stays `500ms`. The
   per-instance override sketched in §7 (precedence per-instance → per-material → style default) is a
   later extension the resolver is already shaped for; not built.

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
- **Enum vs registry-string identity — RESOLVED: enum stays (it's the name, not the identity).**
  Per §5.1 the style name is a non-load-bearing *key*, and the real identity is the (material,
  style) *pair*, validated by the catalog. So the enum is fine as ergonomic, type-safe Razor API;
  the catalog/registry is the extensible, validating layer. Moving to registry-only strings would
  trade Razor type-safety for an extensibility that first-party styles don't need (§10 keeps the
  enums closed). Revisit only if external consumers must add materials/styles without forking.
- Should `MorphMaterial` participate in the `MorphSequence` storyboard at all, or is it purely
  visual? *(Still open; current implementation keeps it purely visual — timing stays on the
  style/transition axis, and a glass surface honours `Step`/`--seq-*` exactly like a neu one.)*
