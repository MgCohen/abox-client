using DocRender.Blocks;

namespace DocRender.Rendering;

/// <summary>
/// The static, hand-authored map from a block <c>type</c> to its render component — the crux of
/// the model. We wrote one render per block type at build time (reading the catalog); at runtime
/// we just look the type up here. The map is <b>1:1</b> — every type has its own component, so a
/// change to one render can never affect another; shared markup lives in <c>Blocks/Layouts/*</c>
/// and shared logic in <see cref="Blocks.BlockBase"/>. A type with no entry falls back to
/// <see cref="UnknownBlock"/> so the view degrades, never crashes.
/// </summary>
public static class BlockRegistry
{
    private static readonly Dictionary<string, Type> Map = new(StringComparer.OrdinalIgnoreCase)
    {
        // Singular prose blocks (delegate to Layouts/ProseLayout).
        ["summary"] = typeof(SummaryBlock),
        ["context"] = typeof(ContextBlock),
        ["expected-result"] = typeof(ExpectedResultBlock),
        ["analysis"] = typeof(AnalysisBlock),
        ["outcome"] = typeof(OutcomeBlock),
        ["verification"] = typeof(VerificationBlock),

        // Plain titled-member collections (delegate to Layouts/CollectionLayout).
        ["scope"] = typeof(ScopeBlock),
        ["decision"] = typeof(DecisionBlock),
        ["question"] = typeof(QuestionBlock),

        // Collections with a distinct member presentation → bespoke markup.
        ["phase"] = typeof(PhaseBlock),
        ["open-question"] = typeof(OpenQuestionBlock),
        ["quotation"] = typeof(QuotationBlock),

        // Guide/rubric families (ABox.Api 0.0.3). procedure nests steps (rendered by ProcedureItem →
        // StepItem, not dispatched here); criterion is a plain titled collection.
        ["procedure"] = typeof(ProcedureBlock),
        ["criterion"] = typeof(CriterionBlock),

        // PREVIEW renders — exploring types we may or may not have demand for. Not yet in the
        // server catalog; registered here so the gallery exercises them. See
        // docs/doc-engine-render-findings.md for the schema hand-off.
        ["diagram"] = typeof(DiagramBlock),     // mermaid / flow-graph source
        ["image"] = typeof(ImageBlock),         // src + alt + caption
        ["link"] = typeof(LinkBlock),           // collection of reference cards
        ["checklist"] = typeof(ChecklistBlock), // collection of togglable items
        ["embed"] = typeof(EmbedBlock),         // sandboxed external iframe (Miro/Figma/…)
    };

    public static Type Resolve(string type) =>
        Map.TryGetValue(type, out var component) ? component : typeof(UnknownBlock);

    public static bool Has(string type) => Map.ContainsKey(type);
}
