# Doc-Engine render findings & server hand-off

Status: spike exploration (June 2026). Home of the work: `spike/doc-render` (throwaway, isolated,
not in `ABox.Client.slnx`). This doc captures what we built on the client side, the requirements/
insights it surfaces for the **server's doc-catalog schema**, and research on embedding external
systems. It is a hand-off companion to `docs/server-handoff.md` and the catalog consumed from the
`ABox.Api` package.

> TL;DR for the server team: jump to [Schema asks](#schema-asks-prioritised).

---

## 1. What changed in the spike (work review)

The renderer was already cleanly layered — two 1:1 registries (`BlockRegistry` block→component,
`DoctypeRegistry` doctype→envelope), shared markup in `Blocks/Layouts/*`, shared logic in
`BlockBase`/`DocEnvelopeBase`. This pass kept that shape and added to it:

- **Demo decoupled from renders.** All fabricated sample data moved out of `Pages/Gallery.razor`
  into `Demo/Fixtures.cs`. The gallery page is now pure presentation (iterate fixtures → dispatch
  through the live registry). Adding a sample never touches the page; adding a render type never
  touches the fixtures. This is the "easy-to-edit, decoupled" ask.
- **Per-type visual identity.** `BlockShell` now emits a `data-type` hook; the stylesheet gives each
  block family its own accent colour + title icon via one `[data-type=…]` line each — no per-component
  CSS. Directly addresses "very similar and ugly". Adding a type's look is one palette line + one icon
  line in `wwwroot/css/app.css`.
- **Foldable blocks.** `BlockShell` gained `Foldable`/`Collapsed` (native `<details>` — zero-JS,
  accessible). Prose & collection layouts pass it through; diagram/embed default to foldable.
- **Groups as tabs.** New `Rendering/GroupTabsView.razor` renders a document's groups as switchable
  tabs (one tab per group), alongside the existing `GroupView` segment band — same `DocGroup` data,
  two presentations.
- **Visual reorder.** New `Rendering/ReorderableCollection.razor` drag-reorders a collection's
  members (HTML5 DnD, local state only).
- **Preview renders** (see §2): `diagram` (mermaid), `image`, `link`, `checklist`, `embed`.

### How to add a render (cheat-sheet)

1. `Blocks/FooBlock.razor` → `@inherits BlockBase`, delegate to `ProseLayout`/`CollectionLayout` or
   write bespoke markup; pass `Type="@Block.Type"` so it picks up per-type styling.
2. Register it in `Rendering/BlockRegistry.cs` (`["foo"] = typeof(FooBlock)`).
3. Add a palette line + icon line in `app.css` (`[data-type="foo"]`).
4. Add a fixture in `Demo/Fixtures.cs` and surface it in `Pages/Gallery.razor`.
5. Collections only: add a `Blocks/Items/FooItem.razor` if members need bespoke presentation.

---

## 2. Preview renders → schema asks

These are **prototyped in the client but not yet in the server catalog.** We built them to see the
render and pin down what the wire format would need. Each is registered in `BlockRegistry` and shown
in the gallery's "Preview renders" section.

### `diagram` (Mermaid / flow-graph) — **high value**
- **Render:** `DiagramBlock` → `MermaidView` (mermaid.js via CDN + tiny `wwwroot/js/doc-render.js`
  interop). Foldable. Offline → visible error box.
- **Body:** raw diagram source (mermaid text). Treated like markdown — a leaf body, not structure.
- **Attrs:** `engine` (enum: `mermaid`; room for `graphviz`/`plantuml` later). Unknown engine →
  fenced code-block fallback so source stays readable.
- **Schema asks:**
  - A `body-type` of `diagram` (or reuse the existing free-text body with an `engine` attr).
  - Decide the **engine enum** the server will allow, and whether it validates the source at all
    (recommend: no — pass through, client renders/degrades).
  - Security: mermaid runs in the browser; we set `securityLevel:'loose'` for the spike. For prod,
    sanitise or pin `securityLevel:'strict'` (no inline HTML in labels).

### `image` — **likely real demand, cheap**
- **Render:** `ImageBlock` → `<figure>` with caption; body is optional supporting prose.
- **Attrs:** `src` (required), `alt`, `caption`.
- **Schema asks:**
  - Where do images **live**? External URL vs server-hosted asset vs attachment id. This is the big
    open question — recommend the server expose an asset/attachment endpoint and have `src` be either
    an absolute URL or an `asset:<id>` the client resolves.
  - `alt` should be **required** for accessibility (catalog `required: true`).

### `link` (collection) — **cheap, broadly useful**
- **Render:** `LinkBlock` (collection) → `LinkItem` preview cards (favicon + host + blurb). Favicon
  from a public service in the spike; prod should self-host or drop it.
- **Members:** `title`, body blurb, attr `url` (required).
- **Schema asks:** model as a **collection** (members all type `link`), consistent with scope/decision.
  Optional `rel`/`kind` attr if we want to distinguish doc-internal links from external.

### `checklist` (collection) — **medium; needs a write path to be more than visual**
- **Render:** `ChecklistBlock` (collection) → `ChecklistItem` togglable lines. Seeded from a
  `checked` attr; **toggle is local/visual only.**
- **Members:** `title`, body blurb, attr `checked` (bool).
- **Schema asks:** the interesting part is **persistence**. If checklists are interactive, the server
  needs a write op (toggle item N of block B in doc D) and an identity for items (see §4). If they're
  read-only snapshots, `checked` as a render attr is enough.

### `embed` (external iframe) — **see §5 for the full research**
- **Render:** `EmbedBlock` → sandboxed `<iframe>` + "open in new tab" fallback. Foldable.
- **Attrs:** `src` (embed URL), `provider` (label), `title`.
- **Schema asks:** see §5 — mainly a **provider allow-list** and an `aspect`/height hint.

---

## 3. Groups: wire-format requirements (for tabs **and** segments)

Groups are a **server-owned feature** with no wire format yet; the client fabricates `DocGroup`s
(`Demo/Fixtures.cs`) to drive both presentations. To ship either, the server needs to emit groups.

**DECISION (owner, June 2026): grouping is _structural_ — it lives in the doc, carried as a
per-block `group` tag in the block's hidden meta comment** (the same invisible `<!-- … -->` line that
already holds `id`). Not a per-user view concern, and a tagging shape rather than nesting.

### Wire format
Today the hidden meta line is `<!-- id: 3 -->`, followed by `key: value` attr lines. Extend the
comment to carry the group tag alongside `id` (comma-separated), so grouping stays invisible to any
plain markdown renderer:

```markdown
## Scope
<!-- id: 3, group: Overview -->

### In scope
...
```

The client buckets **contiguous top-level blocks sharing the same `group` value** into one
`DocGroup`, in document order; untagged blocks render standalone between groups. (Contiguity keeps
ordering/empty-group semantics unambiguous — the earlier worry about tagging.)

### Remaining sub-decision — where the group's display label comes from
The tag needs to yield a human label for the tab/segment header. Options:
1. **Tag value _is_ the label** (`group: Open Questions`) — simplest, zero extra wire. Recommended
   for v1. Downside: renaming a group edits every member's tag; no stable id.
2. **Tag is a slug + a front-matter map** (`group: open-q` + `groups: { open-q: "Open Questions" }`)
   — gives a stable id (good for "remember which tab was open") and one place to rename. More wire.

Recommend starting with (1) and moving to (2) only if we need stable group ids for view state.

### Presentation stays client-side
The same `DocGroup` data renders as either tabs (`GroupTabsView`) or a segment band (`GroupView`).
Server stays presentation-agnostic — just emits the grouping + labels; the client picks the style
(optionally hinted by the doctype/template later).

---

## 4. Fold & reorder: requirements

- **Fold** is purely client-side and needs nothing from the server — but a catalog hint
  (`collapsible: true`, `defaultCollapsed: true` per block type) would let the server say "diagrams
  start collapsed" rather than hard-coding it in the render.
- **Reorder** is visual-only today. To make it real the server needs:
  - **Stable member identity.** Today collection members are positional (no id). Reorder, checklist
    toggle, and per-item comments all need a stable per-member id on the wire (`DocBlock.Id` exists at
    the block level but members don't carry one).
  - A **reorder write op** (move member i→j in collection B of doc D), and a decision on whether order
    is meaningful/persisted per collection type (decisions: probably yes; scope in/out: probably no).

---

## 5. External-system integration research (Miro & friends)

**Question asked:** can we link & embed something like a Miro board?

**Short answer:** yes for Miro (it has an official live-embed + oEmbed), with the usual iframe
caveats. The general pattern is an `embed` block (prototyped) plus a server-side **oEmbed/allow-list**
resolver. The hard constraints are framing security and auth, not the rendering.

### The framing constraint (the thing that bites)
A site renders in an `<iframe>` **only if it lets you** — via `X-Frame-Options` and, modern equivalent,
the CSP `frame-ancestors` directive. If a provider sets `frame-ancestors 'self'` (Figma Make does
exactly this), there is **no client-side workaround** — you must use the provider's official *embed*
URL, which is a different host configured to allow framing. So embedding is **per-provider**, not
generic: you need each provider's embed URL recipe.

### Provider notes
- **Miro** — supported. Official **Live Embed** via direct link:
  `https://miro.com/app/live-embed/{board_id}` in an `<iframe>` (optionally `?moveToViewport=…` or
  `?moveToWidget=…`, `autoplay=true`). Miro also publishes an **oEmbed** endpoint (its pages carry an
  oEmbed `<link>` in `<head>`), so a server resolver can turn a pasted board URL into the embed HTML.
  Private boards still require viewer auth (Miro handles the login inside the frame); a public/"anyone
  with the link" board embeds cleanly.
- **Figma** — has an official embed URL (`figma.com/embed`), but **Figma Make** apps set
  `frame-ancestors 'self'` and refuse framing — link out instead. Lesson: even within one vendor,
  some surfaces frame and some don't.
- **General (YouTube/Loom/etc.)** — oEmbed is the common denominator; most expose an embed URL.

### Recommended architecture
1. **Client:** the `embed` block we built — a **sandboxed** iframe
   (`sandbox="allow-scripts allow-same-origin allow-popups allow-forms"`,
   `referrerpolicy="no-referrer"`) + an always-present "open in new tab" link as the graceful
   degradation when a provider refuses to frame.
2. **Server:** a small **oEmbed resolver + provider allow-list**. Author pastes a normal URL; the
   server resolves it (oEmbed) to a vetted embed URL + provider id and stores *that* in the block.
   The allow-list is the security boundary (no arbitrary iframes from doc content).
3. **Schema:** `embed` block with `provider` (enum from the allow-list), `src` (resolved embed URL),
   `title`, and an optional `aspect` (e.g. `16:9`) or `height` hint for layout.

### Risks / decisions for the server
- **Auth:** embedded private content authenticates *inside* the frame (provider cookies). SSO/deep
  auth is out of scope for v1 — start with public/link-shared boards.
- **CSP on our side:** our own app's CSP `frame-src`/`child-src` must allow the providers we embed —
  another reason for an allow-list rather than open embedding.
- **Privacy:** an embed leaks a request to the provider on doc open. `no-referrer` + lazy-load
  mitigate; a click-to-load poster (load iframe only on user gesture) is the stricter option.

---

## Schema asks (prioritised)

For the server doc-catalog. Ordered by value/effort.

1. **Stable member ids** on collection members — unblocks reorder, checklist persistence, per-item
   comments. (Foundational; do first.)
2. **`image` block** — `src` (URL or `asset:<id>`), `alt` (required), `caption`. Decide asset hosting.
3. **`link` collection** — members with required `url`. Cheap, broadly useful.
4. **`diagram` block** — free-text body + `engine` enum (`mermaid` first). Pass-through, no validation.
5. **Group wire format** — nested `group` blocks with label + stable id; server stays
   presentation-agnostic (client picks tabs vs segment).
6. **`embed` block + oEmbed resolver + provider allow-list** — start with Miro; public boards only.
7. **`checklist` block** — `checked` attr; pair with a toggle write-op only if interactive.
8. **Catalog render hints** (nice-to-have) — `collapsible` / `defaultCollapsed` per block type.

---

## Sources

- [Miro — Live Embed with a direct link](https://developers.miro.com/docs/miro-live-embed-with-a-direct-link)
- [Miro — Live Embed introduction](https://developers.miro.com/docs/miro-live-embed-introduction)
- [Miro — oEmbed support](https://developers.miro.com/docs/oembed-live-embed)
- [Figma Forum — embedding Figma Make via iframe (CSP frame-ancestors)](https://forum.figma.com/ask-the-community-7/is-it-possible-to-embed-figma-make-designs-via-iframe-48485)
- [oEmbed specification](https://oembed.com/)
