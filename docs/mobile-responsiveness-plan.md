# Mobile responsiveness — execution plan

**Status: implemented.** The concrete work inventory for
[`mobile-responsiveness-strategy.md`](mobile-responsiveness-strategy.md) — what to create, tweak,
and change, file by file. Read the strategy first; this doc assumes its decisions (no component
forks, CSS-first, container queries as the Morph convention).

All eight work packages landed as commits on one branch (PR #62) rather than the six PRs
sketched below — same content, same sequencing, same acceptance gates. Deviations from the
letter of the plan are recorded in [Implementation notes](#implementation-notes) at the end.

**The premise this plan is built on:** the app is component/system-driven — a page is a
composition of Morph components and surfaces, and carries almost no layout of its own. So the
work concentrates in the system: **make the theme's values fluid, make the containers queryable,
give each component its narrow form — and every page that composes them becomes responsive
automatically.** Pages only need attention where they hand-roll layout outside the system (and
each of those is a candidate to promote *into* the system, same as `MorphGrid` was).

---

## Work packages

### WP-1 · Theme — the fluid value layer

*Everything here is a tweak to existing files. No component changes yet, but most surfaces get
meaningfully better immediately because their tokenized geometry starts scaling.*

| File | Change |
| --- | --- |
| `src/ABox.Morph/Theme/theme.css` | **Add** the layout token block: spacing scale (`--space-1…6`: 4/8/12/16/24/32px), page frame (`--page-pad: clamp(12px, 3vw, 24px)`, `--page-max: 1080px`, `--page-gutter-y: clamp(16px, 4vw, 32px)`), touch floor (`--tap-min: 44px`), and fluid type for the two sizes that visibly break on phones (`--morph-header-size: clamp(19px, 2.5vw, 22px)` default, `--morph-stat-size: clamp(26px, 4vw, 32px)` default). |
| `src/ABox.Morph/Theme/theme.dark.css` | No change (layout tokens are mode-agnostic — verify nothing needs a dark override). |
| `src/ABox.Morph/Theme/controls.css` | **Add** the touch floor to the shared control vocabulary: under `@media (pointer: coarse)`, `.morph-control { min-height: var(--tap-min); }` — input-based, not viewport-based, so a touch laptop gets it and a narrow desktop window doesn't. Add a documented opt-out class (`.morph-control-dense`) for genuinely dense desktop contexts. |

Component defaults that currently hard-code the values these tokens replace get switched to
consume them (`--morph-panel-pad: 24px` → `var(--space-5)`, header pad, stat pad, card gaps).
Mechanical, low-risk, one commit.

### WP-2 · The container vocabulary — a two-tier component model, made explicit

*The enabling step for every `@container` rule — and a normalization Morph half-has already.
Small diff, needs care.*

Morph already splits, implicitly, into two tiers, and the split should become vocabulary the way
`.morph-control` did for the interactive atoms (promoted out of MorphButton so controls "can't
silently re-invent and visibly disagree"):

- **Atoms** — Button, Chip, Toggle, Slider, Avatar, Circle, Dial, Stat, Image. Sized by their
  content or intrinsics, they carry **no external margins** and adapt only through the tokens
  they inherit. Atoms are **never** CSS containers (`container-type` imposes size containment,
  which breaks shrink-to-fit sizing).
- **Containers** — Stage, Panel, Card, Grid, the **Aperture floor**, and the rearrange engine's
  item hosts. Width-constrained boxes that own three things *for their children*:
  1. **Spacing** — padding inside, gap between children (the `--flow-gap` /
     `.morph-stage > * + *` rule already states the principle: spacing lives at the container,
     no child carries a margin). "Outside" spacing of any component is therefore its *parent*
     container's job — containers all the way up, normalized into the layout.
  2. **Context** — token rescoping. The Cutout/Aperture floor already does exactly this: it
     remaps `--shadow-dark/light` and text colour for everything on it, and nested surfaces
     revert via `--surface-shadow-*` "to any depth" (`cutout.css`). That is the existing proof
     that "a container re-establishes the world for its children" is a Morph concept.
  3. **Queryability** — `container-type: inline-size`, so children adapt to the slot they landed
     in (container queries ask an *ancestor*, never the element itself).

| File | Change |
| --- | --- |
| `src/ABox.Morph/Theme/containers.css` | **New** — the shared vocabulary, parallel to `controls.css`: `.morph-container { container-type: inline-size; }` plus the spacing-ownership contract (padding/gap consumed from the `--space-*` tokens) documented in its header. |
| `src/ABox.Morph/Layout/layout.css` | `.morph-item-host` joins the vocabulary — every item the rearrange engine wraps becomes a queryable slot. |
| `src/ABox.Morph/Components/Panel/panel.css`, `Components/Card/card.css` | Panel (and Card's body, which is the panel's flex child) wear `.morph-container` semantics; their hard-coded pads/gaps move onto the spacing tokens (overlaps WP-1 — land together). |
| `src/ABox.Morph/Surface/aperture.css` | `.aperture-floor` joins as a container — it already rescopes context; it gains queryability and the spacing contract. |
| `src/ABox.Morph/Engine/engine.css` | The stage declares `container-name: stage` — the page-level container, and the thing `MorphGrid` queries for its column collapse. |

**The one real risk in this plan:** `container-type: inline-size` applies size containment on the
**inline axis only** — the element's *width* can no longer be derived from its contents (the
spec's anti-circularity rule: children query the container's width, so the width must not depend
on the children). Containers stay elastic everywhere else: **height remains fully
content-driven**, and parent-driven width (flex-grow, `1fr` tracks, %, min/max) works as normal —
only shrink-to-fit width (`max-content`, inline-block auto-sizing) is lost. Morph's container
tier never used shrink-to-fit width anyway (`MorphGrid` tracks are `minmax(0, 1fr)` precisely so
content can't drive track width), so in practice this costs nothing here. That is safe for boxes whose
width comes from their parent (grid cells, stretched panels, the stage) and **wrong for
shrink-to-fit boxes**. Rule: only width-constrained boxes become containers; never `Chip`,
`Button`, or anything `inline-block`. Second-order risk: containment interacting with the FLIP
engine's rect measurement. Both are exactly what the existing Playwright suite
(`tests/ABox.Morph.Browser/`) asserts — run it green before and after this package, and land
WP-2 as its own PR so a revert is one click.

### WP-3 · Components — narrow forms

*Per-component tweaks, all in each component's own CSS, all `@container` rules. Independent of
each other — can land as one PR or trickle in.*

| Component | File | Narrow form |
| --- | --- | --- |
| **Grid** | `Components/Grid/grid.css` | Migrate the two viewport breakpoints (960/600px) to `@container stage (…)` equivalents — same collapse, but a grid inside a split pane now also collapses correctly. Keep the `@media` rules for one release as fallback, then delete. |
| **Header** | `Components/Header/header.css` | `@container (max-width: 480px)`: flex-direction column, align-items stretch; `.morph-header-actions` wraps below the text block, `flex-wrap: wrap`. (Since implemented: a header hosting a `MorphActionRow` opts out of both — the ⋯ overflow is its narrow form and the band holds one line; see `docs/action-overflow-research.md`.) |
| **Stat** | `Components/Stat/stat.css` | Mostly free via WP-1's fluid `--morph-stat-size`; add a `@container (max-width: 220px)` nudge (tighter padding via `--space-3`). |
| **Dial** | `Components/Dial/dial.css` | `--morph-dial-size` gets a container-aware default (`min(var(--morph-dial-size, 128px), 80cqw)`) so a dial never overflows a tight cell. |
| **Card** | `Components/Card/card.css` | Already narrow-safe (`min-width: 0`, `overflow-wrap: anywhere`) — no change; **document it as the reference pattern**. `.morph-card-foot` gets `flex-wrap: wrap` so action rows never overflow. |
| **Button / Chip / Toggle / Slider** | — | Covered by WP-1's `controls.css` touch floor; no per-component work. |
| **Avatar / Circle / Image** | — | Fixed-intrinsic-size atoms; no narrow form needed. |

### WP-4 · New system pieces

*The only genuinely new components in the plan.*

1. **`MorphSegmentedRow`** — `src/ABox.Morph/Components/SegmentedRow/` (razor + css). The
   canonical pick-one-of-many: a single-row, horizontally scrolling strip of chips/segments with
   `scroll-snap-type: x proximity`, edge fade masks (`mask-image` gradient), and
   `overflow-x: auto` with hidden scrollbar. On wide containers it looks like today's chip row;
   on narrow ones it scrolls instead of wrapping into soup. Retires the wrapping-pill anti-pattern
   flagged in the doc-render brief.
2. **`ViewportInfo`** — `src/ABox.Client.Ui/Core/Viewport/` (client-level, not Morph — Morph
   components stay CSS-adaptive; only feature-level *structural* swaps need C#):
   - `ViewportBand.cs` — `enum ViewportBand { Compact, Medium, Wide }`.
   - `viewport.js` (collocated JS) — three `matchMedia` listeners at the named band edges
     (600/960px, deliberately the same numbers as the CSS convention), invoking .NET only when
     the band changes.
   - `ViewportProvider.razor` — wraps the layout body, exposes `CascadingValue<ViewportBand>`.
   - Registered in `MainLayout.razor`; consumed with `[CascadingParameter] ViewportBand Band`.
   - **House rule (enforced in review):** used only for structural swaps (table ⇄ card list,
     control substitution). Toggling spacing/visibility with it is a smell — that's WP-1/WP-3's job.

### WP-5 · Client shell + heads

*The one place viewport `@media` is legal.*

| File | Change |
| --- | --- |
| `src/ABox.Client.Ui/wwwroot/css/app.css` | `.shell` consumes the frame tokens (`padding: var(--page-pad)`, `margin: var(--page-gutter-y) auto`, `max-width: var(--page-max)`). One shell `@media (max-width: 600px)`: topbar tightens (nav font/padding down, `.topbar-end` gap down); `.btn-row`/`.row` get `flex-wrap: wrap`; `.chip-row` stays (or migrates to `MorphSegmentedRow` per screen). `.inbox-input` row stacks. |
| `src/ABox.Client.Ui/Core/Layout/MainLayout.razor` | Wrap body in `ViewportProvider` (WP-4). Topbar markup unchanged for now — with two nav items it survives 390px with the CSS tweaks alone; a drawer/bottom-nav is deferred until the nav grows. |
| `src/ABox.Client.Web/wwwroot/index.html` + `Maui` + `Welcome` heads | Verify `<meta name="viewport" content="width=device-width, initial-scale=1">` is present and consistent in all three (audit says they exist — confirm `viewport-fit=cover` for MAUI/Android notch safety). |
| `src/ABox.Client.Welcome/wwwroot/css/welcome.css` | Audit against the same tokens (it's a separate head with its own CSS — the sign-in front door is the *most* likely page to be opened on a phone). |

### WP-6 · Guardrail — the phone probe

*New spec in the existing harness; this is what makes the system stay responsive.*

| File | Change |
| --- | --- |
| `tests/ABox.Morph.Browser/specs/mobile-viewport.spec.mjs` | **New.** Viewport `390×844`, touch enabled. Walks the Morph demo pages first (component-level coverage — the system is what we're guarding), asserting per page: (1) no horizontal overflow (`documentElement.scrollWidth <= clientWidth`), (2) every visible `.morph-control` ≥ 44px in both dimensions, (3) a `toHaveScreenshot` narrow baseline. |
| `tests/ABox.Morph.Browser/playwright.config.mjs` | Add the narrow project/profile so the spec runs alongside the existing suite. |
| Client screens (projects / inbox / command center) | Second stage of the same spec, gated on the server (`:5179`) being up — same pattern the existing probes use. |

Land this **early (right after WP-1)** and deliberately let it fail on known-broken screens —
the failure list *is* the WP-7 checklist.

### WP-7 · Page sweep — composition-level fixes

*Should be small if the premise holds. Anything that isn't small is a system gap, not a page bug.*

Walk each real screen at 390px against the WP-6 probe:

- `Features/Projects/ProjectsListPage.razor` + `ProjectCard` — expect free via Grid/Card.
- `Features/Inbox/InboxPage.razor` + `InboxItemCard` — composer row stacks (WP-5).
- `Features/Kpis/KpiStripWidget.razor` — expect free via Grid/Stat.
- `Screens/ProjectCommandCenter.razor` — the densest composition; the real test of the premise.
- `Screens/Spikes/*` — **explicitly out of scope** (spikes are throwaway; fixing them buys nothing).

Rule of engagement for this package: fix pages **only** with tokens and composition (swap a
hand-rolled row for `MorphGrid`/`MorphSegmentedRow`, use `--space-*`). If a page needs its own
`@media` or a new one-off pattern, stop — promote the pattern into Morph instead, then compose it.

### WP-8 · Documentation

- Morph README + `docs/morph-systems-overview.md`: the responsive convention (tokens →
  `@container` → never viewport `@media` in components), which boxes are containers, the
  reference patterns (Card's overflow hygiene, SegmentedRow).
- `CLAUDE.md`: one line pointing at the convention so future agents stop adding ad-hoc `@media`.

---

## Sequencing (PR-sized)

| # | PR | Packages | Depends on |
| --- | --- | --- | --- |
| 1 | Layout tokens + shell frame | WP-1, WP-5 (css part) | — |
| 2 | Phone-viewport probe (expected red on some screens → becomes the checklist) | WP-6 | 1 |
| 3 | Containers (isolated on purpose — the risky one) | WP-2 | 1 |
| 4 | Component narrow forms | WP-3 | 3 |
| 5 | SegmentedRow + ViewportInfo | WP-4 | 1 |
| 6 | Page sweep + docs | WP-7, WP-8 | 2–5 |

Each PR is independently revertable; nothing blocks feature work; every PR after #2 lands against
the probe.

### Per-PR briefs — scope and acceptance criteria

Each brief is written so a session can pick the PR up cold: the WP sections above hold the
file-by-file change details; the brief fixes the boundary (what's in, what's explicitly not) and
the criteria that gate the merge.

**PR 1 — Layout tokens + shell frame** (WP-1 + WP-5 CSS)

- In: the token block in `theme.css`; touch floor + `.morph-control-dense` opt-out in
  `controls.css`; component defaults switched to consume tokens (panel/header/stat pads, card
  gaps); `.shell`/topbar/`.page-head` on the frame tokens + the one shell `@media (max-width:
  600px)`; `.btn-row`/`.row` wrap; viewport-meta audit of the three heads' `index.html` +
  `welcome.css` token audit.
- Not in: no `container-type` anywhere, no `@container` rules, no new components, no markup
  changes beyond the meta tags.
- Accept when: (a) rendered UI at desktop width is pixel-identical or imperceptibly different
  (tokens replaced equal values); (b) at 390px the shell shows no horizontal overflow on
  projects + inbox; (c) all interactive controls ≥ 44px on a touch profile, dense opt-out
  demonstrated somewhere real; (d) `dotnet build ABox.Client.slnx` clean; (e) the Morph demo
  visual baseline (`npm test`, the `visual:` spec) unchanged or intentionally re-accepted.

**PR 2 — Phone-viewport probe** (WP-6)

- In: `specs/mobile-viewport.spec.mjs` (390×844, touch): per-page no-horizontal-overflow
  assertion, `.morph-control` tap-floor assertion, narrow `toHaveScreenshot` baselines; a
  narrow project/profile in `playwright.config.mjs`; client-screen stage gated on `:5179` like
  the existing probes.
- Not in: fixing what it finds. Known-broken screens get `test.fail()` annotations (expected
  failures) — that annotated list IS PR 6's checklist and must appear in the PR description.
- Accept when: (a) suite runs green locally with the expected-failure annotations in place;
  (b) existing animation specs untouched and green; (c) baselines committed; (d) the PR
  description enumerates every `test.fail()` with a one-line symptom.

**PR 3 — The container vocabulary** (WP-2)

- In: `Theme/containers.css` (`.morph-container`, header comment = the contract: spacing
  ownership, context rescoping, queryability, atom/container roster); wired into the bundle the
  same way `controls.css` is; `.morph-item-host`, `.morph-panel`, `.aperture-floor` join;
  stage gets `container-name: stage`. Card/Panel pads move to `--space-*` if PR 1 didn't
  already.
- Not in: zero `@container` rules — this PR only *creates* containers, nothing queries them yet.
  No atom touches (Chip/Button/Avatar/Circle/Stat/Dial/Image unchanged).
- Accept when: (a) full Playwright suite green — FLIP/leaver/aperture specs are the gate, this
  is the containment-vs-engine risk check; (b) desktop visuals unchanged (`visual:` baseline);
  (c) PR 2's probe results unchanged (containers alone must not shift layout); (d) grep
  confirms no `container-type` landed on any atom.

**PR 4 — Component narrow forms** (WP-3)

- In: `grid.css` breakpoints → `@container stage (…)` (keep `@media` fallback one release,
  marked with a removal TODO); Header column form ≤480px container width; Stat tighten
  ≤220px; Dial `min(…, 80cqw)` cap; `.morph-card-foot { flex-wrap: wrap; }`; demo page(s)
  exercising each narrow form so the probe sees them.
- Not in: new components; client-page edits.
- Accept when: (a) each narrow form has a probe baseline at 390px (Grid collapsed, Header
  stacked, Dial capped); (b) a grid inside a narrow *pane* on a wide viewport also collapses —
  the container-vs-viewport win, demonstrated in the demo; (c) desktop baselines unchanged;
  (d) some PR 2 `test.fail()` annotations flip to passing and are removed in this PR.

**PR 5 — SegmentedRow + ViewportInfo** (WP-4)

- In: `Components/SegmentedRow/` (razor + css: single-row `overflow-x: auto`, scroll-snap,
  edge-fade mask, hidden scrollbar, keyboard focus scrolls into view); demo page section;
  `Core/Viewport/` in `ABox.Client.Ui` (`ViewportBand.cs`, collocated `viewport.js` with
  matchMedia listeners at 600/960, `ViewportProvider.razor`, wired in `MainLayout.razor`);
  band edges asserted equal to the CSS convention in one place (constant + comment).
- Not in: retrofitting existing screens (PR 6); any Morph component consuming `ViewportInfo`
  (Morph stays CSS-adaptive).
- Accept when: (a) SegmentedRow demo passes the probe (no overflow, tap floor) and has narrow +
  wide baselines; (b) `ViewportProvider` re-renders subscribers only on band *change* (log/assert
  in a quick interop test or demo counter); (c) `dotnet test` (ArchTests) green — new folder
  respects layering; (d) house rule documented on the provider's doc-comment.

**PR 6 — Page sweep + convention docs** (WP-7 + WP-8)

- In: fix every remaining `test.fail()` from the probe on real screens (projects, inbox,
  command center) using **only** tokens + composition (MorphGrid/SegmentedRow/`--space-*`;
  `ViewportInfo` where the swap is structural); Morph README + `morph-systems-overview.md`
  convention section; the one-line CLAUDE.md pointer.
- Not in: spikes (`Screens/Spikes/*` stay out of scope); new patterns — if a page can't be
  fixed by composition, stop and promote the pattern into Morph as its own follow-up instead.
- Accept when: the Definition of done below holds in full — probe green with zero expected
  failures, zero viewport `@media` in `src/ABox.Morph/Components/*`, animation suite green,
  and no page-local responsive CSS was added.

## Deferred (declared now so they aren't re-litigated)

- **Header action-overflow ⋯ menu** — *since done*: spiked, then promoted as `MorphMenu` +
  `MorphActionRow` (`docs/action-overflow-research.md` carries the adoption notes). Wrapping
  remains the narrow form for plain (non-row) header actions.
- **Nav drawer / bottom nav** — not until the nav outgrows two items; a native-mobile-UX pass
  over the MAUI Android head (gestures, safe-area beyond the meta tag) is its own future effort.
- **Fluid type beyond header/stat** — expand only if the probe shows body-type problems.

## Definition of done

1. WP-6 probe green across demo + client screens at 390×844 — no horizontal overflow anywhere,
   all controls at the tap floor, narrow baselines committed.
2. Zero viewport `@media` rules inside `src/ABox.Morph/Components/*` (grep-checkable; the
   convention made mechanical). *One sanctioned exception during the soak period:* `grid.css`
   keeps its old viewport rules as the container-query fallback, TODO'd for removal.
3. The existing animation/FLIP suite still green (containers didn't break the engine).
4. A new page composed purely of Morph components needs **zero** responsive CSS of its own —
   the premise, verified by the sweep.

## Implementation notes

Where the shipped implementation deviates from the letter of this plan, and why:

- **Grid queries its *nearest* container, not `@container stage`.** WP-3's table said `stage`;
  the nearest container is what makes the acceptance criterion itself ("a grid inside a narrow
  *pane* on a wide viewport collapses") possible. `container-name: stage` exists but has no
  consumer yet. The `@media` fallback is kept *after* the container rules in the cascade, so
  wherever the fallback matches (viewport ≤960px) behaviour is byte-for-byte pre-change.
- **`.morph-grid-fixed` was added** (not in the plan): once panels became containers, a grid
  nested in a card collapsed at *desktop* width (the KPI strip in the command center — three
  small stat tiles in a ~460px slot). Rows of small atoms opt out of the step-down; the consumer
  owns the narrow case. Applied to `KpiStripWidget`.
- **Header/stat pads were not moved onto `--space-*`** — their values (18px, 20px, `16px 22px`)
  are off the 4/8/12/16/24/32 scale, and WP-1's gate was desktop pixel-identity. Only exact-value
  swaps were made.
- **The touch floor also sets `min-width`** — the sweep found the theme toggle at 37px wide.
  The toggle (whose *visual* is the element) floors its own size tokens with `max()` instead of
  stretching, so consumer overrides still win when larger.
- **SegmentedRow's edge fades use `scroll-state()` container queries, not a scroll-driven
  animation** — a scroll-linked Animation never reports finished, which would wedge the engine's
  `waitForAnimations` *and* the probes' `settle()`. Chromium 133+, `@supports`-guarded.
- **The probe's client stage** takes `ABOX_CLIENT_BASE` (the web head shares :5210 with the demo)
  and pins the API base via the head's documented `aboxApiBase` localStorage override, so any
  `GET /projects`/`GET /inbox` server — including a stub — on :5179 unlocks it.
- **The FLIP suite gained a mid-flight leaver-pin assertion** (the review found the cited gate
  didn't actually watch leaver geometry): during L0→L1 the pinned leaver's layout box must sit
  on its FIRST rect within 1px.
- **The `/` gallery fix came for free** — wrapping demo `.row`s shrank the cards' min-content
  enough for the hand-rolled `repeat(2, 1fr)` grid to fit 390px; composing it with `MorphGrid`
  remains the nicer end state but was not needed.
- **Reconciliation with the spacing/grid overhaul (PR #60, merged after this work).** That PR
  landed a library-prefixed geometry ladder (`--morph-space-2xs…2xl` + `--morph-radius-*`) and
  rebuilt `MorphGrid` as one engine with two modes (CAPPED, stepping by the grid's OWN width via a
  `.morph-grid-host` container, and FILL, `data-fill` auto-fit). On merge the two systems were
  unified: the `--space-1…6` ladder in this plan was absorbed into `--morph-space-*` (same values;
  every consumer re-pointed), the grid kept PR #60's engine + step edges (900/640/420, with a
  3-column tier) plus this plan's `.morph-grid-fixed` opt-out, the host's containment declaration
  moved into `Theme/containers.css` (the roster owns ALL size containment), and the `@media` soak
  fallback was dropped — both suites hold narrow-viewport baselines, which is the assurance the
  soak was buying. `--page-*`, `--tap-min`, the fluid type, containers, narrow forms, ViewportBand
  and the guardrail probe are unchanged.
- **The dial's `80cqw` cap became an intrinsic `min(size, 100%)` + `aspect-ratio: 1`** (post-merge
  review round). `cqw` measures the nearest *container*, which in a bare MorphGrid cell is the grid
  host — the full grid — so the cap never protected the tight cell it was written for. Percentages
  resolve against the containing block (a `minmax(0,1fr)` track is definite), so `min(…, 100%)`
  caps by the actual slot in any composition, with zero roster dependency — the FILL-mode idiom
  applied to an atom. Width-axis only + `aspect-ratio` (a block-axis percentage collapses against
  indefinite heights — measured). MorphStat gained Card's `min-width: 0` + `overflow-wrap: anywhere`
  hygiene on both text slots (the load-bearing containment for long values in ~124px KPI cells);
  its ≤220px padding give-back stays for the slots that are real containers. A `MorphGridCell`
  wrapper alternative was evaluated and rejected: opt-in (the motivating bug survives by default),
  silently breaks grid stretch and `.wide` spanning, and duplicates the documented
  `.morph-container`-in-the-track escape.
- **The Welcome head (WP-5 audit)**: `welcome.css` already sizes with `clamp()`/percentage values
  of its own and carries no width `@media`; as a standalone public front door with its own visual
  language it deliberately does not consume the Morph layout tokens. No change was needed; it
  remains outside the token system by design (revisit only if it ever adopts Morph surfaces).
- **Post-ship review round** (thermonuclear + systems-conformance agents): the shell `@media`
  was fenced to the true shell frame — `.row`/`.btn-row` wrap unconditionally (wrap is inert
  until overflow) and the inbox composer's stack became a `@container` rule; shell links
  (`.nav a`, `.back-link`, `.inbox-input`) got the coarse-pointer tap floor and the probe's
  tap assertion widened from `.morph-control` to every interactive element; the convention
  became machine-enforced (`tests/ArchTests` → `ResponsiveTests`: no viewport `@media` outside
  shells, size containment only in `containers.css`, band edges pinned 600/960);
  `ViewportProvider` degrades to `Wide` if its JS module fails to load; the docs' container
  roster was corrected (a grid **track is not a slot** — `MorphGrid` doesn't wrap cells; put a
  Panel/Card/`.morph-container` in the track to make a queryable slot).
