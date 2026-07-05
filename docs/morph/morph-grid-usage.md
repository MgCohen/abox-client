# MorphGrid — usage guide

How to lay out anything on a grid in this app. Read this before hand-writing a
`grid-template-columns` — you almost certainly don't need to.

> **One-line mental model.** There is **one** grid engine. You pick a *mode*
> (how it should collapse), tune a couple of *seams* (columns / cell-floor /
> gap), and it responds to **its own box width** — not the viewport. If you need
> behaviour the seams don't cover, you extend the *engine*, not fork it. Same
> discipline as materials and styles: one contract, customization through seams.

- **Component:** `MorphGrid` — `src/ABox.Morph/Components/Grid/MorphGrid.razor`
- **CSS contract:** `.morph-grid` (+ `.morph-grid-host`) — `src/ABox.Morph/Components/Grid/grid.css`
- **Design history / why it's shaped this way:** `docs/morph/morph-spacing-system.md` §C–§D
  (this doc is the *how-to*; that one is the *why*).

---

## 1. The 30-second version

Wrap your cells in a `<MorphGrid>`. That's it — you get a responsive grid that
collapses as its container narrows.

```razor
@* Up to 3 columns; sheds to 2, then 1, as the grid's own box narrows. *@
<MorphGrid Columns="3">
    @foreach (var p in projects)
    {
        <ProjectCard Project="p" />
    }
</MorphGrid>
```

You do **not** write any grid CSS, any media query, or any breakpoint. The
component renders the container it needs and the engine does the rest.

---

## 2. Pick a mode

The one real decision. Ask: **is the column count meaningful, or is it just
"however many fit"?**

| Your intent | Mode | How to invoke |
|---|---|---|
| "I want **exactly up to N** columns" — N is semantic (a 2-pane compare, a 3-up card row) | **CAPPED** (default) | `<MorphGrid Columns="3">` |
| "I want **as many cells as fit**, each at least this wide" — count follows the width | **FILL** | `<MorphGrid Fill Min="200">` |

### CAPPED (the default)

Lays out *exactly* `Columns` equal tracks, then steps **down** as its box
narrows — never up. The collapse ladder (built into the engine):

```
box ≤ 900px → cap at 3     box ≤ 640px → cap at 2     box ≤ 420px → 1 column
```

`min(Columns, cap)` means a grid only ever sheds columns. A `Columns="2"` grid
stays 2 down to 420px; a `Columns="4"` grid goes 4 → 3 → 2 → 1. Use CAPPED when
the number carries meaning and shouldn't drift with content width.

**The 420px floor is the default — "exactly N" means "up to N, but always 1 on a
phone".** Every CAPPED grid collapses to a single column at ≤420px, including a
`Columns="2"` compare: a two-pane compare squeezed into a phone is unreadable
side-by-side, so stacking is the right call, not a regression.

The one sanctioned escape is **`.morph-grid-fixed`** (via `Class`): it opts the
grid out of the whole step ladder, keeping the authored count in any slot. It
exists for rows of *small atoms* — a KPI/stat strip where three tight columns
genuinely beat stacking (`KpiStripWidget` is the reference consumer) — and the
consumer takes over responsibility for the narrow case. If content cards ever
feel like they need it, they don't; that's a layout smell, not a knob to reach
for.

### FILL (opt-in)

Packs as many cells of at least `Min` px as fit, reflowing continuously
(`auto-fit`). No fixed count, no ladder — the width decides. Use FILL for
galleries, swatch walls, chip clouds — anything where "count" is emergent.

```razor
<MorphGrid Fill Min="200" Gap="md">
    @foreach (var s in swatches) { <Swatch Value="s" /> }
</MorphGrid>
```

**Why FILL matters beyond convenience:** it uses pure intrinsic sizing (no
`@container`, no wrapper dependency), so it is safe on **any** element,
including a live FLIP track. See §6.

---

## 3. Parameter reference

All parameters are optional; the defaults give you a sensible 2-column CAPPED grid.

| Parameter | Type | Default | Mode | What it does |
|---|---|---|---|---|
| `Columns` | `int` | `2` | CAPPED | Maximum equal columns; steps down to fit, never exceeds. Ignored in FILL. |
| `Fill` | `bool` | `false` | — | Switches to FILL mode. |
| `Min` | `int?` | `null` (→ CSS 220) | FILL | Minimum comfortable cell width in px (the reflow floor). Ignored outside FILL. |
| `Gap` | `string?` | `null` (→ `lg`) | both | Track gap as a **spacing-scale step**: `2xs`/`xs`/`sm`/`md`/`lg`/`xl`/`2xl`. |
| `Class` | `string?` | `null` | both | Extra classes on the grid element (for item-level tweaks — *not* for grid CSS). |
| `ChildContent` | `RenderFragment?` | — | both | The cells. |

The `Gap` steps and their pixel values (the shared spacing scale, `theme.css`):

| step | `2xs` | `xs` | `sm` | `md` | `lg` | `xl` | `2xl` |
|---|---|---|---|---|---|---|---|
| px | 4 | 8 | 12 | 16 | **20** | 24 | 32 |

`lg` (20) is the default — omit `Gap` to get it. Use this table to convert an
existing hard-coded gap: a `gap: 24px` becomes `Gap="xl"`, a `gap: 16px` becomes
`Gap="md"`. There is no step between 16 and 20, or 24 and 32 — snap to the
nearest; the scale is intentionally coarse.

Notes:
- `Gap` maps to `--morph-grid-gap: var(--morph-space-<step>)`. It always pulls
  from the shared spacing scale — never pass a raw px value.
- `Columns` and `Fill`/`Min` are mutually exclusive by mode: setting `Fill`
  ignores `Columns`; leaving `Fill` off ignores `Min`.
- Omitting `Min` in FILL mode falls back to a **220px** floor (the CSS default).

---

## 4. Common operations ("how do I…")

### …add a new grid to a page
Use the component. Choose a mode (§2). Nothing else.
```razor
<MorphGrid Columns="2">…</MorphGrid>          @* two-up, collapses to 1 *@
<MorphGrid Fill Min="240">…</MorphGrid>        @* fit-based gallery *@
```

### …change the spacing between cells
Set `Gap` to a scale step — never a literal.
```razor
<MorphGrid Columns="3" Gap="md">…</MorphGrid>
```

### …put a grid inside a narrow region (sidebar, split pane, card)
Do nothing special. The engine collapses by the **grid's own box**, so a
`Columns="3"` grid dropped into a 400px sidebar already renders as 1 column —
even though the window is wide. This is the whole point of the container-query
design; you never wire up per-placement breakpoints.

### …add per-cell styling (alignment, item margins)
Pass a `Class` and style the *items*, not the grid. The grid definition
(columns/gap) stays the engine's job; your class only touches what's inside.
```razor
<MorphGrid Columns="3" Class="tight-cards">…</MorphGrid>
```
```css
/* app-side CSS */
.tight-cards .card { margin: 0; }   /* ✅ item tweak */
.tight-cards { grid-template-columns: …; }   /* ❌ never — that's the engine's */
```

### …make an existing hand-rolled grid use the engine
Delete the `display:grid` / `grid-template-columns` / `gap` CSS and replace the
wrapper with a `<MorphGrid>`. Map the old rule to a mode:
- `repeat(3, 1fr)` → `<MorphGrid Columns="3">`
- `repeat(auto-fit, minmax(200px, 1fr))` → `<MorphGrid Fill Min="200">`
- a `gap: 24px` → `Gap="xl"` (map px → step via the §3 scale table; snap to
  nearest if it isn't an exact step)

The litmus after migrating: `grep grid-template-columns` on your feature should
return nothing.

---

## 5. When it's *correctly* not a MorphGrid

Not everything with `display:grid` is a layout grid. Leave these alone:

- **Single-cell centering** — `display:grid; place-items:center` to center one
  child (e.g. MorphCircle, MorphDial). That's a centering idiom, not a column
  grid. Forcing it through the engine would be miscategorization.
- **Device-keyed page chrome** — the app shell / page-rhythm `@media` retune is
  keyed to the *device*, not a component's box. That's page layout, not a grid.

Rule of thumb: if it has **more than one cell in a row that should reflow**,
it's a grid → use the engine. Otherwise it isn't.

---

## 6. The raw CSS contract (advanced — grids on non-components)

The component is just the *common* consumer. The real contract is CSS, so **any
element can wear `.morph-grid`** and drive it with the same tokens. This is how
the MorphLayout FLIP tracks join the engine without being wrapped in the
component.

```razor
@* A FLIP track (MorphLayout) driven by the engine in CAPPED mode. *@
<div class="morph-grid-host" style="--morph-grid-cols:3">
    <MorphLayout Items="_items" ItemKey="@(c => c.Id)" Class="morph-grid layout-grid">
        …
    </MorphLayout>
</div>
```

The token vocabulary (set on the grid element, or on the host):

| Token | Mode | Meaning |
|---|---|---|
| `--morph-grid-cols` | CAPPED | column cap (integer) |
| `--morph-grid-min` | FILL | cell floor in px (used with `data-fill` attribute) |
| `--morph-grid-gap` | both | track gap; default `var(--morph-space-lg)` |

Two rules when going raw:
1. **CAPPED needs the host.** The `@container` ladder only fires inside a
   `container-type: inline-size` box, so a raw CAPPED grid must sit inside a
   `.morph-grid-host` (the component renders this for you; raw usage must add it).
2. **FILL needs nothing.** It has no `@container`, so it works standalone on any
   element — no host wrapper:
   ```html
   <div class="morph-grid" data-fill style="--morph-grid-min:200px">…</div>
   ```
   Note `data-fill` is a bare (valueless) attribute — its *presence* selects FILL
   (`.morph-grid[data-fill]`); the value is never read. The component emits it as
   `data-fill=""`.

**FLIP-safety (proven, not assumed):** wrapping a live `.morph-layout` track in
the container host is byte-identical to leaving it unwrapped — the host only
scopes the size query, it doesn't sit between the FLIP engine and its track
(leavers still pin to the `position:relative` `.morph-layout`). The experiment
and its verdict are recorded in `docs/morph/morph-spacing-system.md` §D. If you
ever change the host or the engine's containment, **re-run that experiment**
before trusting FLIP.

---

## 7. Extending / editing the engine itself

When a real case needs behaviour the seams don't cover, change the **engine**,
in one place — `grid.css` (+ the matching `MorphGrid.razor` parameter). Because
every grid resolves to the same three tokens, a core change propagates to all
30+ call sites at once. Guidelines:

### Retune the collapse breakpoints
Edit the `@container (max-width: …)` ladder in `grid.css`. The widths are
content-driven — the box width below which N tracks stop holding a comfortable
(~200px) cell — **not** viewport mimics. If you change them, re-verify the
narrow-container cases (the glass compare pane at ~520px is the sharp one — it
must stay 2, not collapse to 1).

Two structural facts about the ladder before you edit it:
- The top two rungs (`≤900`, `≤640`) **clamp** via `min(--morph-grid-cols, N)` —
  they lower the cap but still honour a smaller `Columns`. The bottom rung
  (`≤420`) is a **hard single track** (`minmax(0, 1fr)`), not a clamp — it
  ignores `Columns` entirely. That asymmetry is deliberate (a phone is always
  1-up), so keep the bottom rung absolute when you retune.
- The invariant the ladder assumes: descending thresholds carry
  non-increasing caps (each rung's cap ≤ the rung above). Break that and a grid
  could *gain* columns as it narrows. Preserve it.

### Change the default gap
Edit the `gap:` fallback on `.morph-grid` (currently `var(--morph-space-lg)`).
Every grid without an explicit `Gap` moves together.

### Add a new seam — the two shapes, and which one a "custom ladder" needs
Seams come in two flavours, and picking the wrong one is the trap here:

- **Value seams** feed a token into a CSS *property value* — `Columns`, `Min`,
  `Gap` all work this way (`repeat(var(--morph-grid-cols)…)`, `gap: var(…)`).
  To add one: add the parameter to `MorphGrid.razor`, map it to a token in the
  `Style` getter, consume the token in a property in `grid.css`. This is the
  easy, `var()`-friendly path — use it for anything that's a value.

- **Mode seams** switch a whole *branch* of CSS via an attribute — `[data-fill]`
  is the only one today. To add one: emit a bare attribute from the component
  (like `data-fill`), and gate a CSS branch on it (`.morph-grid[data-mode="x"]`).

**A custom breakpoint ladder is a MODE seam, not a value seam — and this is the
subtlety §7 exists to warn about.** You cannot parameterize the *widths* with a
token: **CSS forbids `var()` (and custom properties) inside an `@container` /
`@media` condition** — `@container (max-width: var(--x))` simply does not work.
So a `--morph-grid-cap-500` token or a numeric `Ladder="500"` is impossible by
this mechanism. The workable design is a **finite set of named ladders** baked
into the CSS, selected by attribute:

```css
/* predefined, because the thresholds must be literal */
.morph-grid[data-ladder="tall"] { … }
@container (max-width: 500px) { .morph-grid[data-ladder="tall"] { … } }
```
```razor
[Parameter] public string? Ladder { get; set; }   // "tall" | "wide" | null=default
```
…emitting `data-ladder="@Ladder"` on the grid. Keep the set small and named for
intent, not for pixel values. Only build this when a real layout needs it — and
when you do, update §2 and §3 here.

### Add a whole new mode
Modes are selected by attribute (`[data-fill]`). A third mode would be a third
attribute branch in `grid.css` and a corresponding bool/param in the component.
Keep the modes mutually exclusive and document the decision in §2's table — the
value of the engine is that the *choice* is small and legible.

**The one rule that protects the FLIP engine:** never put an owl-margin
(`> * + *`) spacing rule on a `.morph-grid` that is also a MorphLayout track —
grids stay `gap`-based. An owl-margin regresses FLIP settle (an un-animated snap
when a leaver's node is removed). Gap is FLIP-safe; margin between items is not.

---

## 8. How it connects (dependencies)

One-directional, shallow:

```
--morph-space-*  (spacing scale, theme.css)
      │  (supplies the default gap)
      ▼
.morph-grid  ── CSS contract (grid.css) ──►  @container ladder (CAPPED) / auto-fit (FILL)
      ▲
MorphGrid.razor  ── maps params → the 3 tokens
      ▲
every page / feature / spike  (demo + ABox.Client.Ui + spikes)
```

The engine depends *downward* on the spacing scale and nothing else; consumers
depend *upward* on the component (or, rarely, the raw CSS contract). No consumer
owns grid CSS — that's what makes a core change propagate.

---

## 9. Verifying a change

Grids are responsive and (sometimes) sit under the FLIP engine, so a CSS-only
edit still deserves a real-browser check:

- **Column counts by width** — sample
  `getComputedStyle(grid).gridTemplateColumns.split(' ').length` at desktop /
  tablet / phone widths; confirm the ladder steps as intended and nothing
  overflows (`scrollWidth <= clientWidth`).
- **FLIP-track grids** — after a reflow (Shuffle / Next on `/layout`), confirm
  `document.getAnimations()` drains to 0 running and no `.morph-item-host` keeps
  a non-identity transform (0 stuck / 0 orphan leavers).
- **The standing tool is the Playwright demo probe** (`tests/ABox.Morph.Browser/`,
  Chromium-only — see CLAUDE.md for setup). Reach for it first. The one-off
  probes recorded in `docs/morph/morph-spacing-system.md` §D were ad-hoc
  scratchpad scripts for the original build, not a maintained harness — use them
  as a reference for *what to sample*, not as a tool to run.

Build + unit tests stay the floor: `dotnet build ABox.Client.slnx` (0 warnings)
and `dotnet test ABox.Client.slnx`.

---

## 10. TL;DR cheat-sheet

```razor
<MorphGrid Columns="3">…</MorphGrid>          @* up to 3, collapses by own box *@
<MorphGrid Fill Min="200">…</MorphGrid>        @* as many ≥200px cells as fit *@
<MorphGrid Columns="2" Gap="md">…</MorphGrid>  @* tune the gap via the scale *@
```
- Count is semantic → **CAPPED** (`Columns`). Count follows width → **FILL** (`Fill`+`Min`).
- Never hand-write `grid-template-columns`. Never pass a px `Gap`.
- Custom need → extend the **engine** with a seam, in `grid.css` + `MorphGrid.razor`.
- Grid on a non-component (FLIP track)? Wear `.morph-grid` raw — CAPPED needs
  the `.morph-grid-host`, FILL needs nothing.
```
