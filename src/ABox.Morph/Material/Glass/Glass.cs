namespace ABox.Morph;

/// <summary>
/// The <b>Glass</b> material's style namespace — translucent, backdrop-blurred frosted panes. Glass
/// owns its own honest style vocabulary, disjoint from neu's, one file each under <c>Styles/</c>:
/// <see cref="Floaty"/> (a floating pane), <see cref="Tint"/> (an accent-tinted pane), and
/// <see cref="Well"/> (a frosted floor that opts into the shared <see cref="MorphStructure.Aperture"/>
/// structure). There is no glass "raised" or "inset" — a style only exists if the material offers it.
/// </summary>
/// <remarks>
/// A <c>partial</c> class: each style contributes its token and tempo from its own file. Glass reads
/// as glass only over texture (a cut-out floor, gradient, image): over a flat fill the backdrop blur
/// has nothing to bite on. Its motion is opacity + blur + settle-scale (not neu's <c>--neu-lift</c>
/// bevel); the frost keyframes shared by the flat panes live in <c>mat-glass.css</c>.
/// </remarks>
public static partial class Glass { }
