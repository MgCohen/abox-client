# Morph next steps — interactive controls

**Status:** 📋 planned (not started) · **Scope:** `src/ABox.Morph` (+ demo) · **Owner:** —

This document is standalone and meant to be picked up cold. It plans the next slice of
the `ABox.Morph` component library: **interactive controls** (toggle, slider, and an
eventual rotary dial), the **shared primitives** they need first, and a few **review
cleanups** that ride along. A separate, independent track — a small library-boundary
cleanup — is parked at the end (§6).

---

## 0. Orientation (read this first if you're new)

`ABox.Morph` is a Razor Class Library: a neumorphic ("soft UI") component set on top of
a FLIP/animation engine. The showcase/demo is `src/ABox.Morph.Demo`, served on
`http://localhost:5210` (`dotnet watch --project src/ABox.Morph.Demo`); its `/components`
page is the live catalog of every component.

The presentational base set already shipped (PR #2): `MorphPanel · Card · Header · Chip ·
Avatar · Stat · Button · Grid · Dial · Image · Circle` — all project-neutral, no business
logic, co-located auto-bundled CSS, shown on `/components`.

### The two "families" — important, this shapes everything below

There are two ways a thing gets the neumorphic look, and they are **not**
interchangeable:

- **Staged surfaces** — `MorphPanel / Card / Stat / Image / Circle / Dial-gauge` compose
  `MorphSurface → MorphRaised | MorphInset | MorphCutout → MorphShape`. `MorphShape`
  (`Engine/MorphShape.razor`) makes the element **participate in the animation stage**: it
  calls `Stage?.Report()`, emits `--depth` / `--rand`, and wraps content in a `.morph-item`
  div. Its shadow (`.neu-raised` / `.neu-inset`, in `Styles/Raised/raised.css` /
  `Styles/Inset/inset.css`) is **large-scale and animated** — every offset is
  `calc(var(--lift) * Npx)`, where `--lift` is a registered `@property` animated 1→0 during
  enter/exit. Resting raised ≈ `10/10/22`px; inset ≈ `5/5/10`px.

- **Control atoms** — `MorphButton`, `MorphChip` do **not** compose the surface
  components. They hand-roll a **smaller-scale, static** shadow directly in their own CSS
  (button raised ≈ `4/4/10`px; chip ≈ `3/3/7`px) and have no stage participation. State is a
  CSS pseudo-class swap (`:active` → inset), no JS.

**All interactive controls are control atoms.** A control is persistent (it doesn't
enter/leave a layout grid), so it must not be a staged surface. Critically, the two
families are different **visual scales** (control bevels are ~3–4px, surface bevels
~5–10px), so a control cannot just reuse `MorphInset` — it would get the wrong, oversized
bevel. Controls need **control-scale primitives**, which today don't exist as shared
tokens; each atom re-derives them. That gap is what Phase 0 fixes.

> Future door (not in scope): the look↔stage coupling lives entirely in `MorphShape`. The
> layout-transition CSS (`raised.css`, the `.morph-item-enter/exit` rules) already proves the
> `.neu-*` look renders without a stage phase. If a *full-size* non-animated surface is ever
> needed, add a `Staged=false` path to `MorphShape` rather than a new family. The interactive
> controls below do **not** need this — they need the control-scale tokens, not surface-scale
> components.

### How this code is verified (and the gap)

| Surface | Location | In `dotnet test` / CI? | Covers |
|---|---|---|---|
| xUnit (engine) | `tests/ABox.Morph.Tests/` | yes | `LayoutPlan` FLIP logic only — **no components/CSS** |
| ArchTests | `tests/ArchTests/` | yes | filesystem structure only (flat `src/` layout) |
| Playwright (Node) | `tests/ABox.Morph.Browser/` | **no — manual** | **`/layout` only.** `/components` has **zero** coverage today |

Consequence: there is currently **no automated proof** that a CSS change leaves the
component visuals unchanged. Phase 0 adds that net before it touches any CSS.

**One-time setup (per worktree), required before any browser gate:**
`pwsh tools/setup-worktree.ps1` (runs `npm ci` + `playwright install chromium`). The
Playwright runner auto-boots the demo on `:5210`; the `:5179` ABox.Server is **not** needed
for the Morph demo.

---

## 1. Decisions to lock before writing control code

Cheap to decide; everything downstream inherits them.

| # | Decision | Recommendation | Why |
|---|---|---|---|
| **D1** | Binding model for Toggle/Slider | Plain `@bind-Value` exposing `Value` / `ValueChanged` / `ValueExpression`. **Do not** inherit `InputBase<T>`. | Keeps the library EditForm-agnostic and framework-light — it's meant to graduate to its own package. Revisit only if validation integration is needed. |
| **D2** | Where shadow/state tokens live | CSS-only, in `Theme/theme.css`. **Not** through the `MorphOptions` DI registry. | `MorphOptions` is for per-*transition* timing; shadows aren't per-transition. Keeping them apart avoids two competing theming systems. |
| **D3** | RTL | Out of scope; documented as a known constraint. | The neumorphic light source is fixed top-left. The Slider (first directional control) should note it, not solve it. |

---

## 2. Phase 0 — Foundations (must land first)

Two PRs, strictly ordered. This is the highest-leverage work: it builds the verification
net the rest of the plan relies on, then extracts the shared primitives the controls
consume.

### PR-A — `/components` verification net (no production change)

Add a Playwright spec `tests/ABox.Morph.Browser/specs/morph-components.spec.mjs` that:

1. navigates to `/components`, waits for Blazor boot + settle,
   `toHaveScreenshot('components-settled.png')`;
2. asserts the interactive **states** a static screenshot misses — focus a `MorphButton`
   and read `getComputedStyle(...).outline`; check `:disabled` opacity; check `:active`
   box-shadow (mirror the `getComputedStyle` sampling already used in
   `specs/morph-layout.spec.mjs`).

Capture the baseline on the **current** (un-refactored) visuals. This baseline is both the
no-visual-change proof for PR-0 **and** the regression net for every later step.

**Gate:** `cd tests/ABox.Morph.Browser && npm test` green; `components-settled.png` committed.

### PR-0 — Extract shared primitives (pure refactor, no visual change)

Two token tiers added to `Theme/theme.css`. Both are **unregistered** custom properties
(plain `--x: …`, **not** `@property`) — a registered, typed property cannot hold a
multi-layer / `inset` box-shadow string.

**(a) Control-scale shadow tokens.** Values below are byte-for-byte identical to today's
hand-rolled shadows, so the refactor is provably pixel-neutral:

```css
/* theme.css :root — canonical resting bevels for control atoms.
   Distinct from the staged .neu-* surfaces, which are larger and --lift-animated. */
--morph-shadow-raised:    4px 4px 10px var(--shadow-dark), -4px -4px 10px var(--shadow-light);
--morph-shadow-raised-sm: 3px 3px 7px  var(--shadow-dark), -3px -3px 7px  var(--shadow-light);
--morph-shadow-inset:     inset 3px 3px 7px var(--shadow-dark), inset -3px -3px 7px var(--shadow-light);
--morph-shadow-inset-sm:  inset 3px 3px 6px var(--shadow-dark), inset -3px -3px 6px var(--shadow-light);
```

Migrate the existing consumers onto them:

| File · selector | Today | Becomes |
|---|---|---|
| `Components/Button/button.css` · `.morph-button` | `4/4/10 D, -4/-4/10 L` | `box-shadow: var(--morph-shadow-raised)` |
| `Components/Button/button.css` · `.morph-button:active` | `inset 3/3/7 D, -3/-3/7 L` | `box-shadow: var(--morph-shadow-inset)` |
| `Components/Chip/chip.css` · `.morph-chip` | `3/3/7 D, -3/-3/7 L` | `box-shadow: var(--morph-shadow-raised-sm)` |
| `Components/Dial/dial.css` · `.morph-dial-well` | `inset 3/3/6 D, -3/-3/6 L` | `box-shadow: var(--morph-shadow-inset-sm)` |

> `D` = `var(--shadow-dark)`, `L` = `var(--shadow-light)`.

**Leave untouched (documented exceptions — do NOT fold into the tokens):**

- **Staged `.neu-raised` / `.neu-inset`** (`raised.css` / `inset.css`) — `--lift`-animated and
  a different (larger) scale than controls; `.neu-raised` is also intentionally **asymmetric**
  (`10/10/22` dark vs `-9/-9/20` light — the light layer is 1px/2px tighter). Sharing a source
  with control tokens would be artificial and risks flattening that asymmetry. Keep as-is.
- **`.morph-button-primary:active`** (`button.css`) — one-off single-layer black tint
  (`inset 3/3/8 rgba(0,0,0,0.28)`), not part of the `D`/`L` family. Leave (or give a clearly
  named `--morph-shadow-primary-active` only if reused).
- **Cutout layers** (`Styles/Cutout/cutout.css` — `.cutout-ring`, `::before`) — bespoke
  deep-bevel art on a dark floor, non-neumorphic colors. Leave.

> Why chip and dial-well get **separate** tokens (`-sm` raised vs `-sm` inset): chip blur is
> 7px, dial-well blur is 6px. Collapsing them to one token would change one of them. Keep them
> distinct.

**(b) Control-state vocabulary.** Today `MorphButton` defines `:focus-visible` (accent
ring), `:disabled` (opacity), and the `:active` press **locally**, with no shared tokens —
so every new control would re-invent and visibly disagree. Promote these to canonical,
reusable CSS in `theme.css` (and a shared class or token set):

- focus ring (`outline: 2px solid var(--accent); outline-offset: 2px`),
- `--morph-disabled-opacity` (today `0.5`),
- the press-inset (reuses `--morph-shadow-inset`),
- a `prefers-reduced-motion` guard for control transitions — the hand-rolled
  `.morph-button` transition currently has **none**; new controls with slide/press motion
  will need one, so make it shared now.

**Gate:** `dotnet test ABox.Client.slnx` green (arch + engine untouched). PR-A baseline
diff **unchanged** — do **not** run `npm run test:update`. A green diff is the
no-visual-change proof. The `:focus-visible` / `:disabled` / `:active` assertions pass.

---

## 3. Phase 1 — Review cleanups (independent; can land anytime)

Small, unrelated to the controls; parallelizable with everything (even before Phase 0).

**PR-1:**

1. **Collapse `MorphAvatar` onto `MorphCircle`.** Today `MorphAvatar.razor` wraps
   `MorphInset` and `avatar.css` re-declares round-surface geometry (`border-radius:50%`,
   `flex:0 0 auto`, `padding:0`, centered, `overflow:hidden`) that **duplicates**
   `circle.css`. The doc/comments already call avatar "the inset specialization of
   MorphCircle" — make that real:
   ```razor
   @* MorphAvatar.razor *@
   <MorphCircle Style="MorphStyle.Inset" Class="@($"morph-avatar {Class}")">@ChildContent</MorphCircle>
   ```
   `avatar.css` then keeps only the deltas (smaller default size, `font-size`); geometry lives
   solely in `circle.css`.
2. **Fix the stale dial caption.** `Demo/Pages/Components.razor` (≈ line 141) describes the
   dial as *"pure CSS conic-gradient, no input"* — wrong. `MorphDial` is an **SVG stroke arc**
   (its own header comment says "not a conic-gradient"). Change the caption to "SVG arc."

**Gate:** build/test green; avatar cards eyeballed unchanged on `/components`; re-accept the
PR-A baseline only if a subpixel genuinely shifts. Caption fix is text-only.

---

## 4. Phase 2 — Interactive controls that fit the patterns

Both depend on **PR-0** (they consume its tokens) and are **independent of each other** —
parallelizable. Each follows the proven `MorphButton` recipe: **native element + unmatched-
attribute splat + CSS-only state**, plus `@bind-Value` per **D1**.

### PR-2 — `MorphToggle`

Neumorphic switch built on a native `<input type="checkbox">` (semantics / focus / keyboard
free). Track is an inset groove (`var(--morph-shadow-inset-sm)`), knob a raised circle
(`var(--morph-shadow-raised-sm)`); `:checked` slides the knob + fills the track with
`--accent`. No JS. `@bind-Value` (`bool`). Splat unmatched attributes (`disabled`, `aria-*`,
`name`) like `MorphButton`. *Validates the `@bind` pattern.*

### PR-3 — `MorphSlider`

Inset-groove track + raised thumb. v1 = a **restyled native `<input type="range">`** (no JS;
keyboard + a11y free). `@bind-Value` (`double`, with `Min` / `Max` / `Step`). Drop to a custom
pointer-drag implementation only if the restyle hits a ceiling. Note **D3** (RTL) in the
component. *Validates value / min / max / step.*

**Gate (each):** `dotnet test` green; live-DOM Playwright probe shows `@bind` round-trips
(interact → bound value updates); computed shadow matches the Phase-0 token; **no console
errors**; and — Blazor-specific — an **interactive-before-hydration** check (a native
`<input>` with `@bind` prerenders inert until the circuit connects; a settled-only screenshot
would miss a disconnected-state bug). New showcase card added; baseline intentionally
re-accepted (`npm run test:update`).

---

## 5. Phase 3 — Interactive dial (GATED — separate decision)

The interactive rotary dial is **not** a drop-in continuation of Phase 2. It abandons three
established patterns at once: there is **no native element** for a rotary knob (so no free
value / keyboard / focus, and `@bind` wraps custom pointer state), it is **not CSS-only**
(needs pointer-capture + angle→value math), and it introduces **per-component JS**. It is
also blocked by a public-API rename. Treat acceptance of JS-interop in the control set as an
explicit decision before starting.

**Two parts (rename first):**

1. **Resolve the naming collision.** The read-only gauge currently owns the name
   `MorphDial`. Rename it **`MorphDial` → `MorphGauge`** ("gauge" = read-only display, "dial" =
   input control), freeing `MorphDial` for the knob. Mechanical but wide: the component folder,
   `.razor`, scoped `dial.css`, the `/components` section header, and usages in
   `Demo/Pages/Dashboard.razor` / `Profile.razor` — grep for every `MorphDial` reference before
   renaming. Do this **before** writing the input so the public name doesn't churn.
2. **Build `MorphDial` (interactive).** Drag-to-rotate sets the value. Pointer math goes in
   the existing **`morph.js` / `Engine/MorphInterop.cs`** (the library's one canonical JS-interop
   home) — not in the `.razor`. Hand-implement a11y: `role="slider"`, `aria-valuenow/min/max`,
   arrow-key handling. Respect `prefers-reduced-motion`.

**Gate:** rename leaves **no** stale `MorphDial` references (grep clean); the interactive probe
drives a real **drag → value change** (a `/layout`-style live-DOM probe, not a screenshot) plus
keyboard assertions (arrow keys change value; ARIA attributes present).

---

## Sequencing at a glance

```
PR-A  /components net ──► PR-0  tokens + state  ──┬──► PR-2  MorphToggle
 (no prod change)         (pure refactor)         └──► PR-3  MorphSlider

PR-1  cleanups (Avatar→Circle, caption)  ── independent, anytime
PR-4  MorphDial→Gauge rename + interactive dial  ── GATED, separate decision
```

| Step | Depends on | Parallel with | Type | Verified by |
|---|---|---|---|---|
| PR-A | — | PR-1 | verification net | new `/components` screenshot + state assertions |
| PR-0 | PR-A | PR-1 | pure refactor | PR-A baseline unchanged; engine/arch tests green |
| PR-1 | — | everything | cleanup | build/test green; visual eyeball |
| PR-2 | PR-0 | PR-3 | feature | `@bind` probe + pre-hydration check; baseline updated |
| PR-3 | PR-0 | PR-2 | feature | `@bind` + min/max/step probe; baseline updated |
| PR-4 | (gate) | — | gated feature | grep-clean rename; drag + keyboard probe |

**Not doing:** a Family-B dependency ArchTest — doesn't fit this flat, single-assembly,
CSS-coupled architecture; the `/components` baseline is the real guard. The `MorphButton`
`VariantClass` ternary — fine at two variants; revisit only if a third lands.

---

## 6. Independent track — library-boundary cleanup

Unrelated to the controls; listed here so it isn't lost. **Lower-risk; a good warm-up.**

### The problem

Page vertical rhythm lives in the demo's `app.css`, keyed off **`.morph-stage`** — a class
**owned by the `ABox.Morph` engine** (emitted by `MorphRouteStage`). The demo reaches into a
library-internal class name: if the engine renames it, demo spacing silently breaks. Layout/
spacing is the *app's* concern; the library should stay spacing-agnostic.

### Current state (`src/ABox.Morph.Demo/wwwroot/css/app.css`)

```css
.morph-stage { --flow-gap: 28px; --flow-label-gap: 14px; }
.morph-stage > * + *             { margin-top: var(--flow-gap); }
.morph-stage > .section-head + * { margin-top: var(--flow-label-gap); }
```

### The fix

Give `MorphRouteStage` a `Class` passthrough so the demo brands the stage element with **its
own** class and keys spacing off that (consistent with the `Class` passthrough every other
component already has):

1. `MorphRouteStage.razor` — add `[Parameter] public string? Class { get; set; }` and render
   `<div class="morph-stage @Class" …>`.
2. `MainLayout.razor` — `<MorphRouteStage Class="page" Body="@Body" />`.
3. `app.css` — rename the three `.morph-stage > …` rules → `.page > …`.

**Effort/verify:** small, no behavior change. Confirm the three pages
(`Components` / `Dashboard` / `Home`) keep identical rhythm (gaps measured at `{14, 28}` today).
Independent of the controls work.
