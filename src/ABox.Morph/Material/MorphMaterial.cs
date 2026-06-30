namespace ABox.Morph;

/// <summary>
/// A Morph <b>material</b> — a named rendering vocabulary (static look <i>and</i> enter/exit motion)
/// that a surface <see cref="MorphStyle"/> is rendered in. The material is the axis orthogonal to
/// style: "raised" is the shape, the material is what it is made of.
/// </summary>
/// <remarks>
/// <see cref="Neumorphic"/> is the look every Morph surface has always had, now named explicitly
/// (see <c>docs/morph-material-style-proposal.md</c>). It is the enum's default (value 0) on
/// purpose: a surface with no material in scope resolves to it, which is why the axis is
/// back-compatible and invisible unless a second material is selected. <see cref="Glass"/> is the
/// second material — a translucent, backdrop-blurred frosted pane; it re-skins the same Raised and
/// Cutout styles through the role-token + <c>mat-*</c>-class seam, touching no engine code.
/// <para>
/// Each material offers only the styles that make sense for it (a catalog, not a forced full
/// matrix): a (material, style) pair the material does not offer fails loud at resolve — the same
/// contract <see cref="MorphOptions.Resolve"/> uses for transitions. Glass omits Inset (a recessed
/// frosted well is a weak idiom); requesting it throws.
/// </para>
/// </remarks>
public enum MorphMaterial
{
    Neumorphic,
    Glass,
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
        MorphMaterial.Glass => "mat-glass",
        _ => throw new ArgumentOutOfRangeException(nameof(material), material, "Unknown Morph material."),
    };
}
