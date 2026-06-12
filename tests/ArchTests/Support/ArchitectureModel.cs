using ArchUnitNET.Domain;
using ArchUnitNET.Loader;
using static ArchUnitNET.Fluent.ArchRuleDefinition;
using Assembly = System.Reflection.Assembly;

namespace ArchTests;

// Single source of truth for the architecture under test — the BASE machinery, with no rules wired yet.
// Production assemblies are DISCOVERED from the output dir (every production dll the csproj glob copied
// in, minus test/demo assemblies), so a new project is governed with zero edits here. The category bands
// and the layer allow-graph that the reference-graph rules read are declared below; today there are NONE
// — this workspace has no layered architecture yet. The scaffolding (Band, Layer, ForbiddenEdges, the
// home-folder helpers) is kept in place so a rule can be added without rebuilding the harness.
internal static class ArchitectureModel
{
    public static readonly Architecture Architecture =
        new ArchLoader().LoadAssemblies(ProductionAssemblies()).Build();

    // The csproj references the production projects, so their dlls sit beside this one. Load them all and
    // drop test/demo assemblies — the production graph, self-assembling. The prefix is the brand-free
    // 'Morph' today; it widens as more libraries land, or flips wholesale at the eventual rebrand.
    private static Assembly[] ProductionAssemblies()
    {
        var assemblies = Directory
            .GetFiles(AppContext.BaseDirectory, "Morph*.dll")
            .Where(path => !Path.GetFileName(path).Contains(".Tests", StringComparison.Ordinal)
                        && !Path.GetFileName(path).Contains(".Demo", StringComparison.Ordinal))
            .Select(Assembly.LoadFrom)
            .ToArray();

        if (assemblies.Length == 0)
            throw new InvalidOperationException(
                $"No production assemblies found in '{AppContext.BaseDirectory}'. The csproj ProjectReference " +
                "that copies them in is broken — the model would be vacuously empty.");

        return assemblies;
    }

    // The agreed home folders for production code under src/ — the only legal top-level places. EMPTY
    // today: the flat workspace has no bucket homes. The placement rule that reads this returns with the
    // structure it governs; add a home only when the structure itself grows.
    public static readonly string[] AgreedHomeFolders = Array.Empty<string>();

    // Folders deliberately tolerated under src/ until they relocate. EMPTY today. Listed explicitly so the
    // placement guard, once written, passes HONESTLY — it still rejects any new stray, and a staleness
    // check forces this list to shrink as folders leave.
    public static readonly string[] PendingEvictionFolders = Array.Empty<string>();

    public static bool IsHomeFolder(string topSegment) =>
        AgreedHomeFolders.Contains(topSegment, StringComparer.Ordinal);

    public static bool IsPendingEviction(string topSegment) =>
        PendingEvictionFolders.Contains(topSegment, StringComparer.Ordinal);

    // A category band, keyed by namespace convention. Base helper; no bands are defined yet.
    private static IObjectProvider<IType> Band(string name, string namespaceRegex) =>
        Types().That().ResideInNamespaceMatching(namespaceRegex).As(name);

    // The layer allow-graph: each band lists the bands it MAY depend on; the down-only forbidden edges are
    // DERIVED from it (ForbiddenEdges), never hand-listed per band. EMPTY today — add bands + Layer entries
    // when a layered architecture lands, and every rule derived from the graph updates for free.
    public sealed record Layer(string Name, IObjectProvider<IType> Types, IReadOnlyList<Layer> MayDependOn);

    public static readonly IReadOnlyList<Layer> Layers = [];

    // Every edge the allow-graph does not permit. Compared by Name so the self-referential record graph
    // never triggers structural record-equality.
    public static IEnumerable<(Layer From, Layer To)> ForbiddenEdges() =>
        from f in Layers
        from t in Layers
        where t.Name != f.Name && f.MayDependOn.All(d => d.Name != t.Name)
        select (f, t);
}
