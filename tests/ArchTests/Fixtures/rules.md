# Architecture rules

The rule book. Each `### ` header **is** a rule, stated as the constraint itself, and is the **single
source of truth** for it; a `[Rule("<header>")]` test in this project enforces it, and `RuleBookTests`
fails the build if a header has no test or a test cites no header. The bullets under a rule carry its
rationale. To add a rule: append a `### ` block here and its tagged test in `RuleTests.cs`,
`StructureTests.cs`, or `ResponsiveTests.cs`. Categories are resolved to types by namespace
convention in `ArchitectureModel`.

The filesystem structure guards are below. The first reference-graph (layer-dependency) rules have
landed too — the client UI's slice-isolation rules in `RuleTests`, governing `ABox.Client.Ui`'s
`Core` / `Features` / `Screens` layering (see `docs/client-architecture.md`). Further layer rules
return as more layered code lands; `ArchitectureModel`'s band/layer scaffold stays ready for them.

---

### Every project sits directly under src
- **Why:** The workspace is flat — one folder per project (`src/<Name>/<Name>.csproj`): libraries, their
  demos, and the client side by side, no `apps/` or `samples/` buckets. A project nested deeper has
  slipped back into the bucketed layout this structure replaced.
- **How:** A filesystem scan (`SourceTree.NonFlatProjects`) — every `*.csproj` under `src/` must be
  exactly one folder deep. Sees projects on disk whether or not they compile, so a parked-but-present
  project under `src/` is governed too.

### No build output lives under src or tests
- **Why:** `UseArtifactsOutput` + a **pinned** `ArtifactsPath` centralize every project's bin/obj into the
  repo-root `/artifacts`. A `bin`, `obj`, or `artifacts` folder under `src/` or `tests/` means a project
  escaped the root `Directory.Build.props`.
- **How:** A filesystem scan (`SourceTree.StrayBuildOutput`) over `src/` and `tests/`, reporting the
  top-most offending folder. The output is gitignored and so invisible to any reference graph — only a
  disk scan can catch it.

### Feature slices do not depend on each other
- **Why:** Each `Features/<X>` slice is self-contained — its UI, its dumb components, and its typed
  API client. A slice reaching into another slice's internals is the vertical-slice anti-pattern: it
  recreates the cross-feature tangle the structure exists to prevent. Shared needs move down into
  `Core`; cross-feature *composition* happens up in `Screens`.
- **How:** An ArchUnitNET slice rule (`RuleTests`) over `ABox.Client.Ui.Features.(*)` — no slice may
  depend on any other. Namespaces match folders, so each feature folder is exactly one slice.

### Component CSS adapts to its container, not the viewport
- **Why:** The responsive system's core convention (`docs/mobile-responsiveness-strategy.md` §Layer 2):
  a component's narrow form must apply when its *slot* is narrow — a tight pane on a wide desktop —
  not just when the screen is. Viewport `@media` in component CSS silently breaks that promise and
  reopens the door to scattered ad-hoc breakpoints. The app shells are the sanctioned exception (the
  shell's container genuinely is the viewport); `grid.css`'s fallback is a TODO'd soak-period one.
- **How:** A stylesheet scan (`StyleSheets.AuthoredCss`) for width-feature `@media` preludes outside
  `wwwroot/css/app.css` / `welcome.css` and the grid soak file. `@container` rules are untouched —
  they ARE the convention.

### Only the container tier declares size containment
- **Why:** `Theme/containers.css` is the curated roster of queryable boxes — Morph's two-tier model.
  Atoms must never be containers: `container-type: inline-size` imposes inline-size containment,
  which kills shrink-to-fit width (the spec's anti-circularity rule). A stray declaration elsewhere
  either breaks an atom or forks the vocabulary.
- **How:** A stylesheet scan for size-containment declarations (`container-type` / `container`
  shorthand carrying `inline-size`) in any authored CSS other than `Theme/containers.css`.
  `scroll-state` containment (state, not size) is not restricted.

### Viewport band edges are 600 and 960 everywhere
- **Why:** The band edges (Compact ≤600 < Medium ≤960 < Wide) are one definition with several
  consumers — `viewport.js`'s matchMedia edges, the shell `@media`, the grid soak fallback,
  `ViewportBand`'s docs. CSS cannot `var()` a media prelude, so the literals must repeat; this rule
  is what keeps the copies from drifting apart.
- **How:** A stylesheet scan collecting every width literal in viewport `@media` preludes (each must
  be 600 or 960) plus a check that `viewport.js` declares `COMPACT_MAX = 600` / `MEDIUM_MAX = 960`.

### Core depends on neither features nor screens
- **Why:** `Core` is the shared kernel every feature builds on (the `ApiQuery` cache, shared layout /
  components). If it depended on a feature or a screen the graph would cycle and the kernel would stop
  being reusable. Dependencies flow one way: `Screens → Features → Core`.
- **How:** An ArchUnitNET rule (`RuleTests`): types in `ABox.Client.Ui.Core` must not depend on
  `ABox.Client.Ui.Features.*` or `ABox.Client.Ui.Screens.*`. The composition root
  (`ABox.Client.Ui.AboxClientUi`) sits outside `Core` by design, so wiring every feature there is allowed.
