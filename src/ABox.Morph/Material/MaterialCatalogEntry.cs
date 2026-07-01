namespace ABox.Morph;

/// <summary>
/// One material's <b>catalog</b> — the set of surface styles it offers. A material implements only
/// the styles that make sense in its vocabulary (Glass omits Inset), so the (material × style) grid
/// is sparse, not a forced full matrix. Registered with <c>AddMaterial</c>; collected into
/// <see cref="MorphOptions"/>, which fails loud on a (material, style) pair no material offers —
/// the same contract <see cref="MorphOptions.Resolve"/> uses for transitions.
/// </summary>
/// <param name="Material">The material this catalog describes.</param>
/// <param name="Styles">The style names (e.g. <see cref="RaisedStyle.Name"/>) the material offers.</param>
public sealed record MaterialCatalogEntry(MorphMaterial Material, IReadOnlyCollection<string> Styles);
