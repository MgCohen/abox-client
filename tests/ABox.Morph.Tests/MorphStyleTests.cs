using ABox.Morph;

namespace ABox.Morph.Tests;

// The per-material style model (docs/morph-per-material-styles-plan.md): each material owns a
// free-form namespace of style tokens; a token carries its own material, cell class, motion and
// structure. There is no shared style enum and no (material × style) catalog to validate — an illegal
// pair is unrepresentable because you can only name a style that exists.
public class MorphStyleTests
{
    [Theory]
    [InlineData(MorphMaterial.Neumorphic, "mat-neu")]
    [InlineData(MorphMaterial.Glass, "mat-glass")]
    public void Each_material_maps_to_its_role_token_class(MorphMaterial material, string expected) =>
        Assert.Equal(expected, material.CssClass());

    // A style implies its material — the token carries it, so there is no independent pair to check.
    [Fact]
    public void A_style_carries_its_own_material()
    {
        Assert.Equal(MorphMaterial.Neumorphic, Neu.Raised.Material);
        Assert.Equal(MorphMaterial.Neumorphic, Neu.Inset.Material);
        Assert.Equal(MorphMaterial.Neumorphic, Neu.Cutout.Material);
        Assert.Equal(MorphMaterial.Glass, Glass.Floaty.Material);
        Assert.Equal(MorphMaterial.Glass, Glass.Well.Material);
    }

    // The cell class is the CSS hook the surface stamps; it is carried on the token, not derived from
    // a (material, style) join. The name is deliberately non-load-bearing (only the CSS reads it).
    [Theory]
    [InlineData("neu-raised", "raised")]
    [InlineData("neu-inset", "inset")]
    [InlineData("neu-cutout", "cutout")]
    [InlineData("glass-floaty", "floaty")]
    [InlineData("glass-tint", "tint")]
    [InlineData("glass-well", "well")]
    public void Each_token_carries_its_cell_class_and_name(string expectedClass, string expectedName)
    {
        var token = All().Single(s => s.CellClass == expectedClass);
        Assert.Equal(expectedName, token.Name);
    }

    // The point of the model: materials own DIFFERENT style sets, not a shared axis with holes. Neu's
    // names and glass's names are disjoint — glass has no "raised"/"inset", neu has no "floaty"/"deep".
    [Fact]
    public void Materials_own_disjoint_style_vocabularies()
    {
        var neu = new[] { Neu.Raised, Neu.Inset, Neu.Cutout }.Select(s => s.Name).ToHashSet();
        var glass = new[] { Glass.Floaty, Glass.Tint, Glass.Well }.Select(s => s.Name).ToHashSet();

        Assert.Empty(neu.Intersect(glass));
        Assert.Equal(new[] { "raised", "inset", "cutout" }.ToHashSet(), neu);
        Assert.Equal(new[] { "floaty", "tint", "well" }.ToHashSet(), glass);
    }

    // Only the cut-out styles need the aperture frame; the rest are flat. Neu.Cutout and Glass.Well
    // are two styles of different materials that both opt into the one shared Aperture structure.
    [Fact]
    public void Only_aperture_styles_carry_the_aperture_structure()
    {
        Assert.Equal(MorphStructure.Flat, Neu.Raised.Structure);
        Assert.Equal(MorphStructure.Flat, Neu.Inset.Structure);
        Assert.Equal(MorphStructure.Flat, Glass.Floaty.Structure);
        Assert.Equal(MorphStructure.Flat, Glass.Tint.Structure);
        Assert.Equal(MorphStructure.Aperture, Neu.Cutout.Structure);
        Assert.Equal(MorphStructure.Aperture, Glass.Well.Structure);
    }

    // A style carries its own motion — no external transition registry to resolve against.
    [Fact]
    public void A_style_carries_its_own_transition()
    {
        Assert.Equal(500, Neu.Raised.Transition.EnterMs);
        Assert.Equal(1100, Neu.Cutout.Transition.EnterMs);
        // Glass states its own tempo: a slower, calmer enter than neu's springy bevel.
        Assert.Equal(660, Glass.Floaty.Transition.EnterMs);
    }

    // Tokens are records (value equality), which is what the demo's style-cycling toggles rely on —
    // there is no enum to switch on any more.
    [Fact]
    public void Tokens_compare_by_value()
    {
        var raisedCopy = Neu.Raised with { };   // a distinct instance with identical values

        Assert.Equal(Neu.Raised, raisedCopy);
        Assert.True(Neu.Raised == raisedCopy);
        Assert.NotEqual(Neu.Raised, Neu.Inset);
        Assert.False(Neu.Raised == Glass.Floaty);
    }

    private static MorphStyle[] All() =>
        [Neu.Raised, Neu.Inset, Neu.Cutout, Glass.Floaty, Glass.Tint, Glass.Well];
}
