# Morph next steps — interactive controls

**Status:** 🚧 in progress · **Scope:** `src/ABox.Morph` (+ demo) · **Owner:** —

> **Built (2026-06-15):** the controls track is shipped — PR-A verification net
> (`specs/morph-components.spec.mjs`: state-vocabulary + `@bind` assertions, live-verified in
> Chromium), PR-0a canonical shadow tokens (`--morph-shadow-raised{,-sm}` / `--morph-shadow-inset`
> in `theme.css`; dial-well took its intended ≤1px unify), PR-0b shared control-state vocabulary
> (`Theme/controls.css` `.morph-control` — focus ring · disabled · reduced-motion), and the two
> controls **`MorphToggle`** + **`MorphSlider`** (`Components/Toggle`, `Components/Slider`), both on
> the native-element + CSS-only + `@bind-Value` recipe. The screenshot baseline is committed for
> Linux only (the platform it was run on); capture the win32 baseline with `npm run test:update`.
> The gate on §5 **`MorphKnob`** was then opened deliberately — it ships stacked on this work,
> built **on** the shared vocabulary (`.morph-control` + `--morph-shadow-*`); see §5.
> **Still open:** PR-1's Avatar→Circle collapse (its dial-caption nit was folded in here).

This document is standalone and meant to be picked up cold. It plans the next slice of
the `ABox.Morph` component library: **interactive controls** (toggle, slider, and an
eventual rotary knob), the **shared primitives** they need first, and a few **review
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
regression net for the PR-0a/0b refactor (which expects an empty diff *except* PR-0a's one
intentional dial-well delta) **and** the net for every later step.

**Gate:** `cd tests/ABox.Morph.Browser && npm test` green; `components-settled.png` committed.

### PR-0a — Unify control shadows into canonical tokens

The four control shadows today are **hand-tuned divergence, not design** — button-press inset
is `3/3/7`, dial-well inset is `3/3/6`; nobody specified a 1px blur difference. The goal of this
step is to **delete that drift**, not enshrine it, so the target is the *minimum* canonical set,
accepting a deliberate ≤1px baseline change where values disagree without intent. "No visual
change" is **not** the success criterion — ending the fragmentation is.

Tokens in `Theme/theme.css` — **unregistered** custom properties (plain `--x: …`, **not**
`@property`; a registered/typed property can't hold a multi-layer / `inset` box-shadow string):

```css
/* theme.css :root — canonical control-atom bevels. Distinct from the staged .neu-*
   surfaces, which are larger and --lift-animated. Two raised scales (a deliberate
   element-size gradient: buttons read heavier than chips); one inset. */
--morph-shadow-raised:    4px 4px 10px var(--shadow-dark), -4px -4px 10px var(--shadow-light);
--morph-shadow-raised-sm: 3px 3px 7px  var(--shadow-dark), -3px -3px 7px  var(--shadow-light);
--morph-shadow-inset:     inset 3px 3px 7px var(--shadow-dark), inset -3px -3px 7px var(--shadow-light);
```

**Three tokens, not four — and not two.** The `raised` / `raised-sm` split is kept *only*
because it encodes a real intent: shadow scale tracks element scale (a chip is a smaller,
lighter element than a button). The `inset` split is **dropped** — button-press `3/3/7` and
dial-well `3/3/6` differ by 1px of blur with nothing behind it, so they collapse to one token.
If the raised size-gradient ever stops being a stated design rule, collapse that too.

> Update (§5): the size-gradient *did* grow — `MorphKnob` added a third raised scale,
> `--morph-shadow-raised-lg` (`7/7/16`), on its first use. The "three tokens" count above is the
> Phase-0 starting point; the raised family is now `lg / (base) / sm`, still one scale per real
> element size (knob > button > chip), exactly the intent this paragraph protects.

Migrate consumers (`D` = `var(--shadow-dark)`, `L` = `var(--shadow-light)`):

| File · selector | Today | Becomes | Visual |
|---|---|---|---|
| `Components/Button/button.css` · `.morph-button` | `4/4/10` raised | `var(--morph-shadow-raised)` | identical |
| `Components/Button/button.css` · `.morph-button:active` | `inset 3/3/7` | `var(--morph-shadow-inset)` | identical |
| `Components/Chip/chip.css` · `.morph-chip` | `3/3/7` raised | `var(--morph-shadow-raised-sm)` | identical |
| `Components/Dial/dial.css` · `.morph-dial-well` | `inset 3/3/6` | `var(--morph-shadow-inset)` | **+1px blur (intentional unify)** |

**Leave untouched (documented exceptions — do NOT fold in):**

- **Staged `.neu-raised` / `.neu-inset`** (`raised.css` / `inset.css`) — `--lift`-animated, a
  larger scale than controls; `.neu-raised` is intentionally **asymmetric** (`10/10/22` dark vs
  `-9/-9/20` light). Sharing a source with control tokens would be artificial and risks
  flattening that asymmetry.
- **`.morph-button-primary:active`** (`button.css`) — one-off single-layer black tint
  (`inset 3/3/8 rgba(0,0,0,0.28)`), not in the `D`/`L` family. Give it a named token only if reused.
- **Cutout layers** (`Styles/Cutout/cutout.css`) — bespoke deep-bevel art, non-neumorphic colors.

**Gate:** `dotnet test` green. PR-A baseline diff is empty **except** the dial-well's intentional
≤1px shadow change — re-accept the baseline (`npm run test:update`) with that single delta
reviewed and called out in the PR. Every other control stays pixel-identical.

### PR-0b — Extract the control-state vocabulary

Separate PR from 0a on purpose: this **relocates** rules, which can shift CSS specificity /
cascade order, so it is *not* trivially pixel-neutral and needs its own state checks — don't
contaminate 0a's clean proof with it.

Today `MorphButton` defines `:focus-visible` (accent ring), `:disabled`, and the `:active` press
**locally**, with no shared definition — so every new control would re-invent and visibly
disagree. Promote to canonical, reusable CSS in `theme.css` / a shared class:

- focus ring (`outline: 2px solid var(--accent); outline-offset: 2px`),
- the press-inset (reuses `--morph-shadow-inset`),
- a `prefers-reduced-motion` guard for control transitions — the hand-rolled `.morph-button`
  transition has **none** today; new controls with slide/press motion will need one.

> Not here: a `--morph-disabled-opacity` token. `MorphButton` is its only consumer today —
> tokenize on the *second* consumer (in PR-2/Toggle), not speculatively.

**Gate:** `dotnet test` green; PR-A computed-style assertions (`:focus-visible` outline,
`:disabled` opacity, `:active` shadow) unchanged; baseline screenshot unchanged.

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

Both depend on **PR-0b** (they consume its tokens + state vocabulary) and are **independent
of each other** — parallelizable. Each follows the proven `MorphButton` recipe: **native
element + unmatched-attribute splat + CSS-only state**, plus `@bind-Value` per **D1**. The
`--morph-disabled-opacity` token (deferred from PR-0b) lands here, in whichever control needs
it first.

### PR-2 — `MorphToggle`

Neumorphic switch built on a native `<input type="checkbox">` (semantics / focus / keyboard
free). Track is an inset groove (`var(--morph-shadow-inset)`), knob a raised circle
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

## 5. Phase 3 — Interactive knob (GATED — default is *don't build*)

> **Built (2026-06-15):** the gate was opened deliberately (an explicit decision to accept JS
> interop, on its own branch/PR). `MorphKnob` ships per the design below — named `MorphKnob` (the
> read-only `MorphDial` keeps its name), drag-to-rotate + key handling in `morph.js` /
> `MorphInterop.InitKnobAsync` (not the `.razor`), hand-built a11y (`role="slider"` + `aria-value*`,
> focusable host, arrow/Page/Home/End keys), `@bind-Value` (double) per D1, and a
> `prefers-reduced-motion` guard. Verified by a live-DOM probe (`specs/morph-knob.spec.mjs`):
> real pointer drag + keyboard both move the bound value. **Stacked on the Phase-0/2 work**, so it
> wears `.morph-control` and draws from `--morph-shadow-*` like every other control — only the
> rotary specifics (value arc, indicator pip, `[aria-disabled]` selector) are knob-local.

The interactive rotary control is **not** a drop-in continuation of Phase 2, and it's the only
thing that would drag **JS interop** into the control set. It abandons three established patterns
at once: there is **no native element** for a rotary knob (so no free value / keyboard / focus,
and `@bind` wraps custom pointer state), it is **not CSS-only** (needs pointer-capture +
angle→value math), and it introduces **per-component JS**.

**Default: do not build it until a concrete consumer exists.** Toggle + Slider already deliver
the stateful-control milestone with zero charter cost; the knob is a separate, explicit decision
to accept JS interop — not an automatic "step 3."

**If built — name it `MorphKnob`; do NOT rename the existing gauge.** The shipped read-only
`MorphDial` keeps its name. Naming the new control `MorphKnob` (the precise word for a
drag-to-rotate input) avoids a breaking rename of a public component and the entire
grep-every-usage step — no churn, no stale-ref risk. This is strictly less work than the rename.

Then: drag-to-rotate sets the value; pointer math goes in the existing **`morph.js` /
`Engine/MorphInterop.cs`** (the library's one canonical JS-interop home), **not** the `.razor`.
Hand-implement a11y: `role="slider"`, `aria-valuenow/min/max`, arrow-key handling. Respect
`prefers-reduced-motion`.

**Gate:** an interactive live-DOM probe drives a real **drag → value change** (a `/layout`-style
probe, not a screenshot) plus keyboard assertions (arrow keys change value; ARIA attributes
present).

---

## Sequencing at a glance

```
PR-A  /components net ──► PR-0a shadow tokens ──► PR-0b state vocab ──┬──► PR-2  MorphToggle
 (no prod change)         (unify, ≤1px diff)     (relocate rules)     └──► PR-3  MorphSlider

PR-1  cleanups (Avatar→Circle, caption)  ── independent, anytime
PR-4  MorphKnob (interactive)  ── GATED; default don't-build; no gauge rename
```

| Step | Depends on | Parallel with | Type | Verified by |
|---|---|---|---|---|
| PR-A | — | PR-1 | verification net | new `/components` screenshot + state assertions |
| PR-0a | PR-A | PR-1 | refactor (unify) | baseline empty **except** dial-well's intentional ≤1px delta |
| PR-0b | PR-0a | PR-1 | refactor (relocate) | state assertions + screenshot unchanged |
| PR-1 | — | everything | cleanup | build/test green; visual eyeball |
| PR-2 | PR-0b | PR-3 | feature | `@bind` probe + pre-hydration check; baseline updated |
| PR-3 | PR-0b | PR-2 | feature | `@bind` + min/max/step probe; baseline updated |
| PR-4 | (gate) | — | gated feature | drag + keyboard live-DOM probe |

**Not doing:** a Family-B dependency ArchTest — doesn't fit this flat, single-assembly,
CSS-coupled architecture; the `/components` baseline is the real guard. A `MorphDial`→`MorphGauge`
rename — the new control is `MorphKnob`, so the shipped gauge keeps its name (no breaking churn).
The `MorphButton` `VariantClass` ternary — fine at two variants; revisit only if a third lands.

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
