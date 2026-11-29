# Server brief: doc metadata — what the client needs

**From:** the client (doc-render spike, abox-client PR #61) · **To:** ABox.Server (doc engine)
**Date:** 2026-07-05 · **Backing detail:** `docs/doc-metadata-contract.md` (same repo — the full
worked position; this page is the asks only).

The client has a working per-block interaction layer (hover nudge → context menu → threaded
comments/feedback per block, zero footprint on the doc render). It runs on in-memory data.
Everything below is what's needed server-side to make it real. All wire shapes must originate
in **`ABox.Api`** — sketches here are illustrative, not final.

## The model in 30 seconds

- **Two lanes, split by lifecycle.** Lane A: composer annotations (agent context/reasoning per
  block) — write-once per generation, frozen at delivery, travel **with** the doc. Lane B:
  living conversation (comments/feedback) — mutable, spans generations, lives behind **API+DB**.
- **Git model.** A generation (doc + its lane-A annotations) is immutable, like a commit. Acting
  on feedback produces the *next* generation. Only the "current generation" pointer mutates —
  the client caches by `(doc id, generation)` and revalidates the pointer (ETag → 304).
- **Join key: stable block ids.** Doc, annotations, and threads all address blocks by the same
  server-owned id.
- **Three starter kinds:** `annotation` (lane A), `comment`, `feedback` (lane B). The extension
  point matters more than the set — adding a kind later must not need transport changes.

## The asks, in order

### 1. Re-enable block id emission — the prerequisite for everything (small)

DocEngine already has stable per-block ids that survive edits *and* moves; emission was (we
believe) disabled because nothing consumed them. The renderer is now a consumer: **turn emission
back on.** That's the whole ask — how identity is *maintained* across revisions (regeneration,
split/merge, reuse) stays server-internal and is deliberately not part of the contract. The
client is a pure id-mapper: id present in the current doc → data renders attached; absent →
renders detached. Stability only affects how *often* threads survive a revision, never whether
the client works. Once ids are guaranteed, the client deletes its fragile `type·title` fallback.

### 2. Doc envelope: generation + lane-A presence (medium)

The doc endpoint returns an envelope, not bare content:

```csharp
record DocEnvelope(DocDto Doc, int Generation, BlockAnnotationSummary[] Annotations);
record BlockAnnotationSummary(string BlockId, string Kind, int Count);
```

Eager presence (per-block counts ride with the doc), lazy bodies (below) only as a **size**
optimization — a small annotation set may simply ship whole. Lane A is settled before
publication (whether the composer annotates while writing or in a later pass), so the envelope
is complete and immutable per generation: fully cacheable.

### 3. Lane-A bodies endpoint (small, can be deferred if bodies ship in the envelope)

```csharp
// GET /docs/{id}/generations/{gen}/annotations?block={blockId}
record BlockAnnotation(string BlockId, string Kind, string Body, DateTimeOffset At);
```

### 4. Lane-B threads: read (medium)

```csharp
// GET /docs/{id}/threads         — spans generations, deliberately NOT per-generation
record BlockThread(string ThreadId, string? BlockId, bool Resolved, ThreadEntry[] Entries);
record ThreadEntry(string Author, string Kind, string Body, DateTimeOffset At);
// BlockId null ⇒ doc-level thread; detached thread keeps its BlockId but the block is gone.
```

Orphan semantics come free from the split: a dropped block's lane-A annotations die with the old
generation (correct — generation-scoped); its lane-B threads survive and the client renders them
detached ("block removed in revision N").

### 5. Review submission: write (doc-engine feature, needs design on your side)

Feedback submits as **one structured bundle** per review pass (a single comment is a bundle of
one), on the same surface where docs are requested:

```csharp
// POST /docs/{id}/reviews
record ReviewSubmission(int Generation, ReviewComment[] Comments);
record ReviewComment(string? BlockId, string Kind, string Body);   // kind: comment|feedback
```

Proposed division (push back if wrong): the client sends the bundle **structured**; the **doc
engine** flattens it into the composer's prompt. Rationale: prompt-crafting is server-owned and
should evolve without a client redeploy; and the entries must live on as addressable lane-B
threads (resolvable, re-showable) — a client-flattened prose string destroys the structure the
server would then have to re-parse. The composer still receives one coherent prompt; it's just
assembled on the side that owns prompting. Response may literally be the next generation's
envelope — which fits the git model exactly.

## Decisions we need from you

1. **Kind governance** — are kinds catalog-governed like block types (client 1:1-renders each,
   degrades unknowns) or a plain string, best-effort? Client prefers catalog-governed — it's the
   exact pattern the block-render catalog already proves.
2. **Submit's promise** — what does `POST /reviews` guarantee: immediate revision, queued, or
   inert until something triggers the composer?
3. **Resolve semantics** — who resolves a thread (user only, or the composer when a revision
   addresses it)? Does a new generation auto-resolve / auto-detach / leave threads untouched?
4. **Author identity** — the client has no identity layer yet; what's the minimum viable
   `Author` field?
5. **Parse-where** — DocEngine tracking blocks as objects (ids surviving moves) suggests docs
   aren't just markdown strings server-side. If so, shipping a structured block tree (JSON)
   instead of markdown is natural — the annotations sidecar becomes a sibling field of the same
   response, and the client's markdown parser becomes dead code. Not urgent, but decide it
   together with the envelope shape, not after.

## What the client guarantees in return

- **Strictly read-only w.r.t. the doc** — the renderer authors nothing, attaches nothing, and
  does no reasoning: block → id + type → render; data joins by id. All mechanical lookups.
- **No dependency on id stability** — only on id presence. Everything about maintaining
  identity is yours to change freely.
- **Unknown kinds degrade gracefully** (given catalog governance), same as unknown block types.
- The render layer already talks only to a session seam, so swapping its in-memory backing for
  these endpoints touches no block render — the client side of this contract is largely built.
