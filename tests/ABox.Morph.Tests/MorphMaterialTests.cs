using ABox.Morph;
using Microsoft.Extensions.DependencyInjection;

namespace ABox.Morph.Tests;

public class MorphMaterialTests
{
    // The catalog as AddMorph wires it: neumorphic offers every style, glass offers raised + cutout.
    private static MorphOptions Catalog() =>
        new([], [NeumorphicMaterial.Catalog, GlassMaterial.Catalog]);

    [Theory]
    [InlineData(MorphMaterial.Neumorphic, "mat-neu")]
    [InlineData(MorphMaterial.Glass, "mat-glass")]
    public void Each_material_maps_to_its_role_token_class(MorphMaterial material, string expected) =>
        Assert.Equal(expected, material.CssClass());

    // The cell class is the {prefix}-{style} join the style component stamps — the CSS unit each
    // (material, style) pair is implemented under (e.g. .glass-raised). Same style name, different
    // material → a different, disjoint class (the peer model, proposal §5).
    [Theory]
    [InlineData(MorphMaterial.Neumorphic, "raised", "neu-raised")]
    [InlineData(MorphMaterial.Neumorphic, "cutout", "neu-cutout")]
    [InlineData(MorphMaterial.Glass, "raised", "glass-raised")]
    [InlineData(MorphMaterial.Glass, "cutout", "glass-cutout")]
    public void Cell_class_joins_material_prefix_and_style(MorphMaterial material, string style, string expected) =>
        Assert.Equal(expected, material.CellClass(style));

    [Theory]
    [InlineData(MorphMaterial.Neumorphic, "raised")]
    [InlineData(MorphMaterial.Neumorphic, "inset")]
    [InlineData(MorphMaterial.Neumorphic, "cutout")]
    [InlineData(MorphMaterial.Glass, "raised")]
    [InlineData(MorphMaterial.Glass, "cutout")]
    public void EnsureStyle_passes_for_an_offered_pair(MorphMaterial material, string style) =>
        Catalog().EnsureStyle(material, style);  // does not throw

    [Fact]
    public void EnsureStyle_throws_for_a_style_the_material_does_not_offer()
    {
        // Glass omits Inset (a recessed frosted well is a weak idiom) — the catalog fails loud.
        var ex = Assert.Throws<InvalidOperationException>(
            () => Catalog().EnsureStyle(MorphMaterial.Glass, "inset"));

        Assert.Contains("Glass", ex.Message);
        Assert.Contains("inset", ex.Message);
    }

    [Fact]
    public void EnsureStyle_throws_for_a_material_that_was_never_registered()
    {
        // An options bag with no materials registered offers nothing — every pair fails loud.
        var empty = new MorphOptions([], []);

        Assert.Throws<InvalidOperationException>(
            () => empty.EnsureStyle(MorphMaterial.Neumorphic, "raised"));
    }

    [Fact]
    public void The_first_party_catalogs_cover_what_AddMorph_registers()
    {
        Assert.Equal(MorphMaterial.Neumorphic, NeumorphicMaterial.Catalog.Material);
        Assert.Equal(MorphMaterial.Glass, GlassMaterial.Catalog.Material);

        // Glass is a strict subset: raised + cutout, no inset.
        Assert.Contains("raised", GlassMaterial.Catalog.Styles);
        Assert.Contains("cutout", GlassMaterial.Catalog.Styles);
        Assert.DoesNotContain("inset", GlassMaterial.Catalog.Styles);
    }

    // ── Step 5: per-material tempo override (proposal §7.1) ──────────────────

    // The composite key a per-material override lives under — prefix/style, slash-separated so it
    // never collides with the cell class (prefix-style).
    [Theory]
    [InlineData(MorphMaterial.Glass, "raised", "glass/raised")]
    [InlineData(MorphMaterial.Neumorphic, "cutout", "neu/cutout")]
    public void Transition_key_joins_prefix_and_style_with_a_slash(MorphMaterial material, string style, string expected) =>
        Assert.Equal(expected, material.TransitionKey(style));

    [Fact]
    public void Resolve_prefers_a_per_material_tempo_override_over_the_style_default()
    {
        var styleDefault = new TransitionDefinition("raised", ExitMs: 440, EnterMs: 500, DepthStep: 0, ScatterMax: 0);
        var glassOverride = new TransitionDefinition("glass/raised", ExitMs: 700, EnterMs: 900, DepthStep: 0, ScatterMax: 0);
        var options = new MorphOptions([styleDefault, glassOverride], []);

        // Glass has an override registered → gets it; neu has none → falls back to the style default.
        Assert.Equal(900, options.Resolve(MorphMaterial.Glass, "raised").EnterMs);
        Assert.Same(styleDefault, options.Resolve(MorphMaterial.Neumorphic, "raised"));
    }

    [Fact]
    public void Resolve_by_material_falls_back_to_the_style_default_when_no_override()
    {
        var styleDefault = new TransitionDefinition("raised", 440, 500, 0, 0);
        var options = new MorphOptions([styleDefault], []);

        // No override for either material → both resolve to the same style default object.
        Assert.Same(styleDefault, options.Resolve(MorphMaterial.Glass, "raised"));
        Assert.Same(styleDefault, options.Resolve(MorphMaterial.Neumorphic, "raised"));
    }

    [Fact]
    public void Resolve_by_material_throws_when_neither_override_nor_style_default_exists()
    {
        var options = new MorphOptions([], []);

        Assert.Throws<InvalidOperationException>(() => options.Resolve(MorphMaterial.Glass, "raised"));
    }

    [Fact]
    public void AddMaterialTransition_registers_under_the_composite_key_so_only_that_material_sees_it()
    {
        var options = new ServiceCollection()
            .AddMorph()
            .AddMaterialTransition(MorphMaterial.Glass, RaisedStyle.Transition with { EnterMs = 999 })
            .BuildServiceProvider()
            .GetRequiredService<MorphOptions>();

        Assert.Equal(999, options.Resolve(MorphMaterial.Glass, "raised").EnterMs);                       // glass sees the override
        Assert.Equal(RaisedStyle.Transition.EnterMs, options.Resolve(MorphMaterial.Neumorphic, "raised").EnterMs); // neu keeps the default
    }
}
