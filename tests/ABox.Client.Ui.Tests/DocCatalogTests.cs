using ABox.Client.Ui.Features.Docs;

namespace ABox.Client.Ui.Tests;

public class DocCatalogTests
{
    // A trimmed-down catalog in the real wire shape: string scalars, list enums, keyed by id. Includes
    // a deliberately adversarial enum ([yes, no]) to prove enum members are not run through truthiness.
    private const string SampleJson =
        """
        {
          "catalogVersion": "7",
          "blocks": {
            "summary": {
              "type": "summary",
              "description": "One-paragraph what-and-why.",
              "body": { "type": "markdown" },
              "rubric": { "tight": "One tight paragraph." }
            },
            "phase": {
              "type": "phase",
              "collection": "true",
              "group": "Phases",
              "description": "One step.",
              "attrs": {
                "status": { "enum": ["todo", "doing", "done"], "default": "todo" },
                "blocking": { "enum": ["yes", "no"] }
              },
              "body": { "type": "markdown" }
            },
            "rule": {
              "type": "rule",
              "collection": "true",
              "group": "Rules",
              "description": "One guarantee.",
              "labels": { "Why": { "required": "true" }, "Outcome": { "required": "false" } },
              "body": { "type": "markdown" }
            }
          },
          "doctypes": {
            "feature-plan": {
              "docType": "feature-plan",
              "description": "Build or change a feature.",
              "blocks": ["summary", "phase"],
              "required": ["summary", "phase"],
              "attrs": { "status": { "enum": ["draft", "approved"], "default": "draft" } }
            }
          }
        }
        """;

    private static DocCatalog Sample() => DocCatalog.Parse(SampleJson);

    [Fact]
    public void Parses_version_blocks_and_doctypes()
    {
        var catalog = Sample();

        Assert.Equal("7", catalog.CatalogVersion);
        Assert.Equal(["phase", "rule", "summary"], catalog.Blocks.Keys.OrderBy(k => k));
        Assert.Equal(["feature-plan"], catalog.Doctypes.Keys);
    }

    [Fact]
    public void Reads_collection_group_and_body()
    {
        var catalog = Sample();

        var summary = catalog.Block("summary")!;
        Assert.False(summary.Collection);
        Assert.Null(summary.Group);
        Assert.Equal("markdown", summary.BodyType);

        var phase = catalog.Block("phase")!;
        Assert.True(phase.Collection);
        Assert.Equal("Phases", phase.Group);
    }

    [Fact]
    public void Reads_attrs_with_enum_and_default()
    {
        var status = Sample().Block("phase")!.Attrs["status"];

        Assert.Equal(["todo", "doing", "done"], status.Enum);
        Assert.Equal("todo", status.Default);
    }

    [Fact]
    public void Enum_members_are_kept_verbatim_not_coerced()
    {
        // The whole point of not blind-coercing: a [yes, no] enum must survive as strings, not collapse
        // into booleans. blocking.Enum keeps "yes"/"no" even though they are truthiness keywords.
        var blocking = Sample().Block("phase")!.Attrs["blocking"];

        Assert.Equal(["yes", "no"], blocking.Enum);
    }

    [Fact]
    public void Reads_labels_with_required()
    {
        var rule = Sample().Block("rule")!;

        Assert.True(rule.Labels["Why"].Required);
        Assert.False(rule.Labels["Outcome"].Required);
    }

    [Fact]
    public void Reads_doctype_blocks_required_and_attrs()
    {
        var featurePlan = Sample().Doctype("feature-plan")!;

        Assert.Equal(["summary", "phase"], featurePlan.Blocks);
        Assert.Equal(["summary", "phase"], featurePlan.Required);
        Assert.Equal(["draft", "approved"], featurePlan.Attrs["status"].Enum);
    }

    [Fact]
    public void Unknown_type_resolves_to_null()
    {
        var catalog = Sample();

        Assert.Null(catalog.Block("does-not-exist"));
        Assert.Null(catalog.Doctype("does-not-exist"));
    }

    [Theory]
    [InlineData("true", true)]
    [InlineData("TRUE", true)]
    [InlineData("yes", true)]
    [InlineData("on", true)]
    [InlineData("1", true)]
    [InlineData("false", false)]
    [InlineData("no", false)]
    [InlineData("0", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Truthy_follows_engine_truthiness(string? value, bool expected) =>
        Assert.Equal(expected, DocCatalog.Truthy(value));

    [Fact]
    public void CheckInstance_is_compatible_on_match()
    {
        var result = Sample().CheckInstance("7", "feature-plan", ["summary", "phase"]);

        Assert.True(result.IsCompatible);
        Assert.True(result.VersionMatches);
        Assert.True(result.DoctypeKnown);
        Assert.Empty(result.UnknownBlockTypes);
    }

    [Fact]
    public void CheckInstance_flags_version_mismatch()
    {
        var result = Sample().CheckInstance("6", "feature-plan", ["summary"]);

        Assert.False(result.VersionMatches);
        Assert.False(result.IsCompatible);
        Assert.Equal("7", result.PackagedVersion);
        Assert.Equal("6", result.InstanceVersion);
    }

    [Fact]
    public void CheckInstance_lists_unknown_block_types_distinctly()
    {
        var result = Sample().CheckInstance("7", "feature-plan", ["summary", "mystery", "mystery"]);

        Assert.Equal(["mystery"], result.UnknownBlockTypes);
        Assert.False(result.IsCompatible);
    }

    [Fact]
    public void CheckInstance_flags_unknown_doctype()
    {
        var result = Sample().CheckInstance("7", "mystery-doc", ["summary"]);

        Assert.False(result.DoctypeKnown);
        Assert.False(result.IsCompatible);
    }

    // Integration: the catalog actually ships in the referenced ABox.Api package and loads through the
    // provider. Guards the embedded-resource name, the package version (0.0.2+ carries the catalog), and
    // the product vocabulary the client renders against.
    [Fact]
    public void Loads_real_catalog_from_packaged_assembly()
    {
        var catalog = DocCatalogProvider.Load();

        Assert.NotEmpty(catalog.CatalogVersion);

        // Product doctypes are present (the superset also carries internal rulebook/test-template).
        Assert.NotNull(catalog.Doctype("feature-plan"));
        Assert.NotNull(catalog.Doctype("research"));

        // A representative collection block keeps its group and fixed-set status attr.
        var phase = catalog.Block("phase")!;
        Assert.True(phase.Collection);
        Assert.Equal("Phases", phase.Group);
        Assert.Equal(["todo", "doing", "done", "blocked"], phase.Attrs["status"].Enum);
    }
}
