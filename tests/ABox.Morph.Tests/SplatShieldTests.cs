namespace ABox.Morph.Tests;

// The splat shield (Components/SplatShield.cs): a component's @attributes splat must not be able
// to replace the attributes the component authors its structure from — a splatted `type` on the
// toggle, `popover` on the menu, `class` anywhere. Reserved keys are dropped; everything else
// passes through, and the common no-op path returns the caller's dictionary untouched.
public class SplatShieldTests
{
    [Fact]
    public void Null_splat_stays_null() =>
        Assert.Null(SplatShield.Shield(null, ["class"]));

    // No reserved key present → the exact input instance comes back (no per-render allocation
    // for the well-behaved consumer, and no accidental reordering/copying).
    [Fact]
    public void Clean_splat_passes_through_as_the_same_instance()
    {
        var attrs = new Dictionary<string, object> { ["aria-label"] = "More", ["data-x"] = "1" };

        Assert.Same(attrs, SplatShield.Shield(attrs, ["type", "class"]));
    }

    [Fact]
    public void Reserved_keys_are_dropped_and_the_rest_survive()
    {
        var attrs = new Dictionary<string, object>
        {
            ["type"] = "submit",
            ["aria-label"] = "More",
            ["popovertarget"] = "elsewhere",
        };

        var safe = SplatShield.Shield(attrs, ["type", "popovertarget"]);

        Assert.NotNull(safe);
        var pair = Assert.Single(safe);
        Assert.Equal("aria-label", pair.Key);
        Assert.Equal("More", pair.Value);
    }

    // HTML attribute names are case-insensitive — a shield that only matched exact case would be
    // bypassed by `Type=...`.
    [Fact]
    public void Matching_is_case_insensitive()
    {
        var attrs = new Dictionary<string, object> { ["Type"] = "submit", ["ROLE"] = "dialog" };

        var safe = SplatShield.Shield(attrs, ["type", "role"]);

        Assert.NotNull(safe);
        Assert.Empty(safe);
    }
}
