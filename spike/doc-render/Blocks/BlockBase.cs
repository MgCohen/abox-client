using DocRender.Parsing;
using Microsoft.AspNetCore.Components;

namespace DocRender.Blocks;

/// <summary>
/// Shared base for every block render — the logic seam under the 1:1 components. Each block
/// type has its own component (so editing one render can never touch another), but they share
/// the <see cref="Block"/> parameter and the small attr helpers here rather than re-declaring them.
/// Markup is shared separately via <c>Layouts/ProseLayout</c> and <c>Layouts/CollectionLayout</c>.
/// </summary>
public abstract class BlockBase : ComponentBase
{
    [Parameter, EditorRequired] public DocBlock Block { get; set; } = default!;

    protected string? Attr(string key) => Block.Attr(key);
}
