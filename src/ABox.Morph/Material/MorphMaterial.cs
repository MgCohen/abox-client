namespace ABox.Morph;

/// <summary>
/// A Morph <b>material</b> — a named rendering vocabulary (static look <i>and</i> enter/exit motion)
/// that a surface <see cref="MorphStyle"/> is rendered in. The material is the axis orthogonal to
/// style: "raised" is the shape, the material is what it is made of.
/// </summary>
/// <remarks>
/// Today there is exactly one — <see cref="Neumorphic"/> — the look every Morph surface has always
/// had, now named explicitly (see <c>docs/morph-material-style-proposal.md</c>). It is the enum's
/// default (value 0) on purpose: a surface with no material in scope resolves to it, which is why
/// the axis is back-compatible and invisible until a second material is registered. A second
/// material (Glass) lands in a later phase together with its CSS bindings and a style catalog.
/// </remarks>
public enum MorphMaterial
{
    Neumorphic,
}

internal static class MorphMaterialExtensions
{
    /// <summary>
    /// The host CSS class that binds this material's surface role tokens (see <c>Material/mat-*.css</c>).
    /// Stamped onto the <c>.morph-item</c> by <c>MorphShape</c>; the style CSS reads the role tokens it sets.
    /// </summary>
    public static string CssClass(this MorphMaterial material) => material switch
    {
        MorphMaterial.Neumorphic => "mat-neu",
        _ => throw new ArgumentOutOfRangeException(nameof(material), material, "Unknown Morph material."),
    };
}
