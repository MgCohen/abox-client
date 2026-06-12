namespace ArchTests;

// Physical-placement guards: they read the project folders on disk (SourceTree), not a loaded assembly
// graph, so they catch a stray the moment it lands — even uncompiled or solution-excluded code (src/Web
// is parked). Namespace-matches-folder is enforced separately by IDE0130 at compile time.
//
// The reference-graph (layer-dependency) rules in RuleTests stay empty until this workspace grows layers;
// these two filesystem guards are the live rule book today.
public class StructureTests
{
    [Rule("Every project sits directly under src")]
    public void EveryProjectIsFlatUnderSrc()
    {
        var strays = SourceTree.NonFlatProjects();
        Assert.True(strays.Count == 0,
            $"""
            Projects are not flat under src/ (expected src/<Name>/<Name>.csproj):
            {Bullets(strays)}
            The workspace is one folder per project — no apps/ or samples/ buckets. Move the project up
            to a bare src/<Name>/ folder, or split a nested project into its own top-level folder.
            """);
    }

    [Rule("No build output lives under src or tests")]
    public void NoBuildOutputUnderSource()
    {
        var strays = SourceTree.StrayBuildOutput();
        Assert.True(strays.Count == 0,
            $"""
            Build output (bin/obj/artifacts) escaped into the source tree:
            {Bullets(strays)}
            The only legal home is the repo-root /artifacts (UseArtifactsOutput + a pinned ArtifactsPath
            in Directory.Build.props). A stray here means a project escaped the root props.
            """);
    }

    private static string Bullets(IEnumerable<string> items) =>
        string.Join(Environment.NewLine, items.Select(i => $"  * {i}"));
}
