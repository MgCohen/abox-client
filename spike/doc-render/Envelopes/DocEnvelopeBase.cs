using DocRender.Catalog;
using DocRender.Parsing;
using Microsoft.AspNetCore.Components;

namespace DocRender.Envelopes;

/// <summary>
/// Shared base for the doctype envelope renders. An envelope is the second registry tier: it draws
/// the doc-level chrome (kind label, status badge, front-matter fields, completeness check) and
/// wraps the block body as <see cref="ChildContent"/>. One 1:1 component per doctype, same as blocks.
/// </summary>
public abstract class DocEnvelopeBase : ComponentBase
{
    [Parameter, EditorRequired] public DocInstance Doc { get; set; } = default!;
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>The doctype this envelope renders — supplies required-set and status default.</summary>
    protected abstract DoctypeSpec Spec { get; }

    protected string Status => Front("status") ?? Spec.StatusDefault;
    protected string? Source => Front("source");
    protected string? Front(string key) => Doc.FrontMatter.TryGetValue(key, out var v) ? v : null;

    /// <summary>Required block types (catalog) absent from the document, in declared order.</summary>
    protected IReadOnlyList<string> Missing =>
        Spec.Required.Where(r => Doc.Blocks.All(b => b.Type != r)).ToList();
}
