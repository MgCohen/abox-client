# Document metadata lanes — contract proposal (hand-off brief for ABox.Server)

**Status:** client-side proposal, 2026-07-05. Born from the doc-render spike's per-block
interaction layer (PR #61) and the design discussion it forced. Nothing here is wire-final:
every shape below must originate in **`ABox.Api`** (the server owns the contract; the client
only binds it — see `docs/shared-contracts.md`). This brief exists so that conversation starts
from a worked position instead of a blank page.

**The question it answers:** how data gets attached to a document — both directions — without
polluting the document itself. Candidate mechanisms considered: everything in the doc; a
data-only sidecar document; API + DB; a mix.

## Vocabulary

| Role | Who | Does |
|------|-----|------|
| **Composer** | The agent (server-side) authoring a document | Writes the blocks — and is the only party with "reasoning that doesn't belong in the doc body" |
| **Doc engine** | Server machinery around it | Owns the format, catalog, block ids, generations, endpoints; structures and delivers what the composer produced |
| **Renderer** | The client (`spike/hosted/doc-render`, later `ABox.Client.Ui`) | Turns the delivered document into the visual artifact; strictly read-only w.r.t. the doc — authors nothing, attaches nothing |

## The rule: split by lifecycle, not by direction

"Metadata" is two different kinds of data. Where each lives follows from its lifecycle, not
from whether it flows in or out:

- **Lane A — generation-scoped annotations** (agent context over blocks). Composer reasoning,
  open questions, confidence notes. Produced by the composer, keyed to one doc **generation**,
  meaningless against any other generation. → **Travels with the document** (static, sidecar);
  an optional on-demand endpoint exists only to keep big bodies out of the doc payload (size,
  never freshness — see decisions 2–3).
- **Lane B — living conversation** (user comments / feedback / questions, resolve state,
  eventually multi-author). Mutable, accumulates over time, deliberately **spans generations**
  (a comment must survive the revision it caused). → **API + DB**, fetched on demand, posted
  incrementally.

Why not everything in the doc: lane B is mutable multi-author data and has no business inside a
generated artifact (bloat, noisy diffs, and the doc engine would have to manage data it doesn't
own). Why not everything behind the API: lane A is snapshot-coupled — storing it separately
from the doc invites version skew (generation-5 reasoning shown against a generation-6 doc) and
extra round-trips for data that is always wanted with the doc.

## Decisions already taken (client-side)

1. **The lifecycle split is accepted.** The original "sidecar vs API vs mix" question dissolves:
   each lane gets its natural home.
2. **Annotation timing is a non-issue.** Documents are not composed on client request: the
   composer writes them at the server's own pace and they are stored, ready, before any client
   sees them. Whether the composer annotates while writing or in a later pass, the set is
   settled **before publication** — so lane A is **frozen at delivery**: write-once per
   generation, complete in the envelope, cacheable with the doc. (Even an on-demand
   composition still finishes — doc *and* annotations — before it ships.) Hard rule kept:
   annotations attach to a generation and never mutate the doc; a regeneration starts a fresh
   set.
   **"Frozen" means per-generation, not forever** — the git model. A generation (doc +
   annotations, one pair) is immutable like a commit; acting on feedback produces the *next*
   generation, which may change both, shipped together. The only mutable thing is the pointer
   ("current generation of this doc"), like a branch head. So the client caches snapshots by
   `(doc id, generation)` — immutable, never stale — and cheaply revalidates only the pointer
   (e.g. ETag on the envelope: "still gen 5?" → 304, else the new pair). No real-time push
   needed; freshness is checked when the client asks.
3. **Eager presence, lazy bodies — as a size optimization only.** Per-block summaries/counts
   ride with the doc; big payloads (reasoning transcripts, thread contents) can be separate
   on-demand fetches. Since lane A is frozen at delivery, this is purely about payload size —
   a small annotation set may simply ship whole in the envelope. Adopted as a contract
   principle now — painful to retrofit.
4. **Sidecar transport folds into the open *parse-where* question.** If the server moves to
   returning a structured block tree (JSON) instead of markdown, the sidecar is trivially a
   sibling field of the same response. Don't decide this one standalone.

## The join key: stable block ids

Everything above joins on block identity: doc, annotations, and threads all address blocks the
same way. Today the client anchors on the doc engine's `<!-- id: N -->` (with a fragile
`type·title` fallback) — fine for a spike, not for real data. The prerequisite for both lanes:

- Block ids are **server-owned** and **generation-stable**: a block edited in a revision keeps
  its id; a genuinely new block gets a new one. The composer is exactly the actor most likely
  to renumber ordinals when regenerating, so this must be an explicit doc-engine guarantee, not
  an accident of authoring.
- **Status: the doc engine already has this.** DocEngine has the machinery to stamp a stable id
  onto every block — stable across edits *and* moves — though emission may currently be turned
  off because nothing consumed it. So the ask is to **re-enable emission** (the renderer is now
  a consumer), not to build the capability. Identity is engine-owned infrastructure, not
  composer discipline — strictly stronger than any convention asking the composer to be careful.
  Once ids are guaranteed present, the client deletes its `type·title` fallback rather than
  hardening it.
- Orphan semantics fall out of the storage split for free: when a revision drops a block, its
  lane-A annotations vanish with the old generation (correct — they were generation-scoped),
  while its lane-B threads survive and render as detached ("block removed in revision N").
- **The client is indifferent to how stability is achieved.** The renderer is a pure mapper:
  block arrives → id + type → render; attached data joins by id; an id present in the current
  doc renders attached, one absent renders detached. All mechanical lookups — no client code
  depends on ids being stable across generations. Stability decides only how *often* threads
  survive a revision (an outcome quality entirely in server hands), never whether the client
  works. So everything about *maintaining* identity — regeneration, split/merge, id reuse —
  is server-internal, not part of this contract.

## Shape sketches (illustrative, not wire-final)

```csharp
// ── Lane A ─────────────────────────────────────────────────────────────
// The doc endpoint returns an envelope, not bare content:
record DocEnvelope(DocDto Doc, int Generation, BlockAnnotationSummary[] Annotations);
record BlockAnnotationSummary(string BlockId, string Kind, int Count);   // eager presence

// GET /docs/{id}/generations/{gen}/annotations?block={blockId}          // lazy bodies
record BlockAnnotation(string BlockId, string Kind, string Body, DateTimeOffset At);

// ── Lane B ─────────────────────────────────────────────────────────────
// GET /docs/{id}/threads                                                // spans generations
record BlockThread(string ThreadId, string? BlockId, bool Resolved, ThreadEntry[] Entries);
record ThreadEntry(string Author, string Kind, string Body, DateTimeOffset At);
// BlockId null ⇒ doc-level thread; a detached thread keeps its BlockId but the block is gone.

// POST /docs/{id}/reviews — feedback submits as a bundle (single comment = bundle of one),
// so the agent receives one coherent prompt per review pass, not N disconnected pokes:
record ReviewSubmission(int Generation, ReviewComment[] Comments);
record ReviewComment(string? BlockId, string Kind, string Body);         // kind: comment|feedback|question
```

The client is already shaped to receive this: the render layer talks only to a session seam
(`DocCommentSession`), so swapping its in-memory backing for these endpoints touches no block
render. Lane A arrives as a second read-only cascade surfacing in the same per-block panel.

## Open questions for the server team

1. **Id emission** — *answered in principle*: DocEngine already stamps stable per-block ids
   that survive edits and moves; emission may be temporarily disabled because nothing consumed
   it. The only ask: **re-enable it** — the renderer now consumes ids. How identity is
   *maintained* across revisions (regeneration, split/merge, id reuse) is server-internal and
   deliberately **not** a contract question: the client is a pure id-mapper and behaves
   identically either way (see join-key section).
2. **Annotation taxonomy** — which kinds exist (reasoning / open-question / confidence / …),
   and is the set catalog-governed like block types, so the client can 1:1-render each kind and
   degrade unknowns?
3. **What a submitted review becomes** — immediately a prompt to the agent, queued, or inert
   until a human triggers a revision? Defines what the client's submit button promises.
4. **Resolve semantics** — who resolves (user only, or the agent when a revision addresses the
   comment)? Does a new generation auto-resolve, auto-detach, or leave threads untouched?
5. **Author identity** — the client has no identity yet; what's the minimum viable author field?
