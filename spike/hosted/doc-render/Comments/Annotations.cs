namespace DocRender.Comments;

/// <summary>One lane-A entry: a composer note attached to a block, frozen with its generation.
/// Mirrors the wire sketch handed to the server (docs/server-brief-doc-metadata.md ask #3) —
/// the server addresses blocks by id; the client maps id → anchor and renders, nothing more.</summary>
public sealed record BlockAnnotation(string BlockId, string Kind, string Body, DateTimeOffset At);

/// <summary>The lane-A sidecar of one doc generation — what would ride in the doc envelope
/// (brief ask #2). Small sets ship whole, so presence (per-block counts) is derived here rather
/// than carried as separate <c>BlockAnnotationSummary</c> records; the summary/bodies split is a
/// size optimization only.</summary>
public sealed record DocAnnotations(int Generation, IReadOnlyList<BlockAnnotation> Annotations);

/// <summary>
/// Fabricated sidecars, keyed by sample doc — the server stand-in for the envelope's annotation
/// field (the same move as the gallery's fabricated group: prove the render before the server
/// emits the data). Composer voice: context and reasoning that informed the doc but doesn't
/// belong in its body. Docs without a sidecar exercise the degrade path (no chip, no strip).
/// </summary>
public static class AnnotationFixtures
{
    public static DocAnnotations? For(string docFile) =>
        docFile == "git-feature.plan.md" ? GitFeature : null;

    private static readonly DateTimeOffset T = new(2026, 7, 2, 14, 30, 0, TimeSpan.Zero);

    private static readonly DocAnnotations GitFeature = new(Generation: 3,
    [
        new("1", "annotation",
            "This plan was cut down from a combined S2+Box draft — everything orchestration-shaped " +
            "moved out to B1/B2 so the git substrate ships on its own. If the scope feels narrow, " +
            "that's deliberate.", T),
        new("1", "annotation",
            "“Useful on its own” is load-bearing: the flows UI wants a real PR surface before the " +
            "Box exists, which is why S2 is not gated on any Box milestone.", T),
        new("2", "annotation",
            "The two-band split (Domain vs Features) mirrors the repo's arch tests — Domain ↛ Features " +
            "is enforced, so the seam placement described here isn't stylistic; it's what the tests allow.", T),
        new("6", "annotation",
            "Squash was considered and rejected for L1, not overlooked: it rewrites the parent, which " +
            "breaks descendant retargeting — the whole point of the merge-commit choice. Squash stays " +
            "on the table for L2 only (see the Level-2 open question).", T),
        new("9", "annotation",
            "The lease-clobber was observed, not theorized: spike S2.1a lost a force-push to a background " +
            "fetch mid-run. That incident is why --force-if-includes reads as mandatory rather than " +
            "recommended.", T),
        new("14", "annotation",
            "Same bar as the rebuild on purpose — the reviewer already knows this checklist, so " +
            "verification here adds no new process.", T),
    ]);
}
