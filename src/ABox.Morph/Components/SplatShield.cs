namespace ABox.Morph;

// Blazor renders @attributes with rightmost-wins semantics, and every splatting component places
// the splat last — so a splatted key silently REPLACES anything the component authored on the same
// element. For most keys that is the point (the consumer wins), but the attributes a primitive
// BUILDS ITS STRUCTURE from must not be replaceable by accident: a splatted `type` would stop the
// toggle being a checkbox, a splatted `role`/`popover` would kill the menu's keyboard contract and
// light dismiss, a splatted `class` would strip the control vocabulary. Each component passes the
// attribute names it authors; those keys are dropped from the splat — the sanctioned channels
// (the Class param, the dedicated params) remain the way to influence them. Everything else
// (aria-*, data-*, disabled, name, handlers the component doesn't own) passes through untouched.
internal static class SplatShield
{
    /// <summary>The splat minus the component's reserved (authored) attribute names.
    /// Returns the original dictionary untouched when nothing is reserved — the common path
    /// allocates nothing.</summary>
    public static IDictionary<string, object>? Shield(
        IDictionary<string, object>? attributes, string[] reserved)
    {
        if (attributes is null
            || !attributes.Keys.Any(k => reserved.Contains(k, StringComparer.OrdinalIgnoreCase)))
        {
            return attributes;
        }

        var safe = new Dictionary<string, object>();
        foreach (var pair in attributes)
        {
            if (!reserved.Contains(pair.Key, StringComparer.OrdinalIgnoreCase))
                safe[pair.Key] = pair.Value;
        }

        return safe;
    }
}
