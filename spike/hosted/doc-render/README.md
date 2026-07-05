# spike/hosted/doc-render — block-based document renderer

**Throwaway spike.** Proves the render model for the server's block-based document engine. Not in
`ABox.Client.slnx`; never builds with the real client. **To revert: delete this whole folder** and
its one-line entry in the demo's `Spikes/SpikeManifest.cs` (the parser harness lives inside this
folder, under `verify/`).

**Hosted, not standalone.** This is a Razor Class Library **hosted inside `ABox.Morph.Demo`** at
`/spikes/doc-render`, lazy-loaded on navigation (it used to be its own WASM app + Cloudflare project).
The demo's `spike/hosted/*` glob picks it up as a project reference; `SpikeManifest` lists it on the
`/spikes` index and names the assemblies to lazy-load; the demo's `<BlazorWebAssemblyLazyLoad>` entries
keep it out of the demo's eager boot set. Its pages opt into the spike's own `MainLayout` (chrome +
scoped CSS via `HeadContent` + one-time catalog load). See `docs/spike-hosting-plan.md`.

## The model it proves

The catalog is the **published server contract**: the spike parses it at runtime from the embedded
`ABox.Api.doc-catalog.json` in the `ABox.Api` package (`Catalog/DocCatalogProvider.cs`) — the single
source of truth, no hand-transcribed copy. What stays **build-time** is the *rendering*: we read the
catalog once and hand-write a render per block type. At runtime the input is a document; we identify
its block types and dispatch each to the render we already wrote. Types the catalog defines but we
have no render for (e.g. `criterion`, `rule`) degrade to the unknown-block fallback.

```
build time (us, reading the catalog)        runtime (a document arrives)
  one render per block type (1:1)              DocParser  : markdown → neutral block tree
  one envelope per doctype (1:1)               DocView    : doctype → envelope (DynamicComponent)
  two static registries:                       BlockView  : block type → render (DynamicComponent)
    docType → envelope, block type → render    → a fresh view composed from our renders
```

Two tiers, both **1:1** registries: the doctype **envelope** draws doc-level chrome (kind, status
badge, front-matter, a completeness check against the catalog's `required` set) and wraps the block
body; each **block** dispatches to its own render. Shared markup lives in `*/Layouts/*` and shared
logic in `BlockBase` / `DocEnvelopeBase`, so a 1:1 component is a thin file that can change without
touching its siblings.

## Layout

| Path | Role |
|------|------|
| `Catalog/DocCatalog.cs` | The catalog model + JSON parser (ported from the client's `Features/Docs`). Parses the packaged `doc-catalog.json` into blocks/doctypes. |
| `Catalog/DocCatalogProvider.cs` | Loads the embedded `ABox.Api.doc-catalog.json` from the `ABox.Api` package at startup and parses it once. |
| `Catalog/BlockCatalog.cs` | Group→type / singular-type resolver the parser needs, **derived** from the parsed catalog (`LoadFrom`) — no longer hand-transcribed. |
| `Catalog/DoctypeCatalog.cs` | Per-doctype knowledge the envelopes need (`required` set + `status` enum/default), **derived** from the parsed catalog. |
| `Parsing/DocModel.cs` | `DocInstance` / `DocBlock` — the neutral tree the renders consume. |
| `Parsing/DocParser.cs` | Markdown instance → block tree (front matter, `##`/`###`, `<!-- id -->`, attr lines, body; skips the generated INDEX). Handles the `procedure`→`step` third nesting level (`####`, ordinal lifted from the heading). |
| `Blocks/*.razor` | **One render per block type** (14 1:1 components) + `UnknownBlock` fallback, on Morph primitives. Bodies render via Markdig. |
| `Blocks/BlockBase.cs`, `Blocks/Layouts/*.razor` | Shared logic (the `Block` param + attr helpers) and shared markup (`ProseLayout`, group-wrapper `CollectionLayout`) the 1:1 block renders delegate to. |
| `Comments/*` | The per-block **interaction layer**: `BlockActions.cs` declares the block context menu's actions (data-driven — one line per new action); `BlockMenu.razor` is the page-level context menu they render in; `CommentStore.cs` is the in-memory per-doc session (comments + the lane-A sidecar + the overlays' open-state — the seam that later posts back to the server); `Annotations.cs` is the lane-A prototype — wire-shaped composer-annotation records + a fabricated sidecar for `git-feature` (the envelope stand-in); `CommentDialog.razor` is the page-level, theme-wearing modal the threads open in. The chips themselves live in `BlockShell` — every block passes through it, so every block gets the 💬/✦ + right-click for free (see below). |
| `Blocks/Items/*.razor` | Per-type item renders (`PlainItem`, `PhaseItem`, `OpenQuestionItem`, `QuotationItem`, `ProcedureItem`, `StepItem`) — one member of a collection, split out so an item can stand alone (gallery) as well as inside its group. |
| `Rendering/GroupView.razor` | Renders a **group** (segment): a labelled container bundling blocks of *different* types. `DocGroup` is a proposed shape — the server owns the group feature; the catalog/sample docs we have don't emit it, so the gallery renders one from fabricated data. |
| `Envelopes/*.razor` | **One envelope per doctype** (`FeaturePlanDoc`, `ResearchDoc`, `GuideDoc`, `RubricDoc`) + `GenericDoc` fallback; `DocEnvelopeBase` + `Layouts/EnvelopeLayout` are the shared seam. |
| `Rendering/BlockRegistry.cs` | The static `type → render` map (1:1). Unknown type → `UnknownBlock`. |
| `Rendering/DoctypeRegistry.cs` | The static `docType → envelope` map (1:1). Unknown doctype → `GenericDoc`. |
| `Rendering/{BlockView,DocView}.razor` | Dispatch one block / wrap the composed body in its doctype envelope. |
| `Pages/DocsPage.razor` | The spike page — fetches a bundled instance (server stand-in) and composes it. |
| `wwwroot/sample-docs/` | 5 real instances (2 `feature-plan`, 1 `research`, 1 `guide`, 1 `rubric`). The catalog itself now comes from the `ABox.Api` package, not a file here. |

## Run

Run the demo host and open the spike from the `Spikes` nav (or go straight to the route):

```
dotnet run --project src/ABox.Morph.Demo          # → http://localhost:5210/spikes/doc-render
```

## Verify

`verify/` is a console harness (a child folder, excluded from the library's globs) that links
the parser sources and prints the parsed tree for all docs, asserting block/member/attr facts
(phase statuses, open-question leans, quotation sources) and that every block resolves to a
registered render:

```
dotnet run --project spike/hosted/doc-render/verify
```

The render itself was checked live (Playwright over the running app): all three docs compose with
correct block/member counts, zero unknown blocks, and no console errors.

## Per-block interaction (comments, feedback, composer notes)

Every rendered block is interactable, with **zero footprint on the document itself**: the doc
renders identically with or without the feature. The in-doc affordances are two head chips: a
hover-revealed 💬 nudge, staying visible (count-badged) once the block has comments, and an
**always-visible ✦** when the composer annotated the block (lane A — notes are content, so
their presence isn't hover-gated).

A click on either chip opens the block's **thread modal** directly, in the spike's dedicated
**overlay glass** — the same deep-violet frosted material as the menu, scaled to a floating
pane over the dimmed doc (a doc surface like the cut-out floor would read wrong here: a
punched-hole material with no well around it). The pane carries the block's `data-type`, so the
per-type accent and title icon apply exactly as in the document (Esc / backdrop / ✕ closes,
Ctrl+Enter submits). A **right-click** anywhere on the block opens the block **context menu**
at the cursor instead — a page-level glass panel whose rows come from `BlockActions`, so
growing the menu is a two-line diff in that one file (a `ThreadKind` declaring the dialog's
framing + the `BlockAction` menu row), no component changes. Placement is the standard
**flip-then-clamp** (`placeMenu` in `doc-render.js`): the menu mounts hidden, is measured,
flips to the other side of the cursor at a right/bottom viewport edge, and only then shows — it
never cuts off. Three actions today, all landing in the block's thread: **Comments**, **Give
feedback**, and **Ask a question** (same thread, different framing; non-comment entries are
kind-tagged).

**Lane A (composer notes) is prototyped** against a fabricated sidecar (`Comments/Annotations.cs`,
shaped exactly like the wire records in `docs/server-brief-doc-metadata.md`; `git-feature` has
one, the other docs exercise the degrade path). The Renderer attaches it to the session when the
doc loads — the envelope stand-in — and the notes surface **read-only** in a gold strip above
the block's thread, tagged with their generation: the composer speaking about the block, not a
participant, so no reply UI. Since most block ids sit on collection *members* (`###` items),
which render inside their group's single shell, member-addressed notes **roll up** into the
collection's panel, labeled per item — that finding is recorded in the contract doc.

It works on all blocks with **zero changes to the 14 per-type renders**, because it rides the
two existing seams:

- `BlockView` cascades the `DocBlock` it dispatches; the Renderer page cascades the doc's
  `DocCommentSession`. `BlockShell` — the shared chrome under every render — arms the nudge and
  the right-click only when **both** are present, so standalone renders (gallery) stay inert.
  The session also carries the overlays' open-state (which block's menu, where; which thread),
  which is how a click in a block reaches the page-level overlays.
- Comments anchor to the doc engine's own block id (`<!-- id: N -->` → `#N`; type·title fallback
  for id-less docs) and are held in an in-memory `CommentStore`, one session per document, for
  the life of the app session.

The store is deliberately a seam, not a feature: the render layer only ever talks to
`DocCommentSession`. Next steps slot in behind it without touching the blocks — pushing a
comment back to the server as a prompt, a real per-block discussion (multi-author), more menu
actions, and agent-attached block metadata (composer reasoning / open questions that don't
belong in the doc body) surfacing in the same panel. How all of that attaches to a document
(two lanes: generation-scoped annotations travel with the doc; living conversation goes
API+DB) is worked out in `docs/doc-metadata-contract.md` — the hand-off brief for the server
team, who own the wire shapes.

## Known gap — responsiveness (deferred)

The block-style spike has no shared responsiveness strategy — only ad-hoc `@media` patches where a
phone visibly broke (the style picker, the header actions, the Margin two-column). This is likely a
**Morph-level** question (its components ship no responsive primitives), not a spike-local one.
Captured as a hand-off brief for a later agent: `docs/doc-render-responsiveness.md`.

## What graduates (and what the server should decide first)

If this model is adopted, the keepers are the **registry + per-type renders + the compose view**.
The open server-side question is **parse-where**: the spike parses the markdown instance client-side,
but the server defines that format and should ideally return a structured block tree (JSON) instead,
so the client never re-implements the grammar. See the parse-where note handed to the server team.
