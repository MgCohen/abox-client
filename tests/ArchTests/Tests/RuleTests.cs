using ArchUnitNET.xUnit;
using static ArchUnitNET.Fluent.ArchRuleDefinition;
using static ArchUnitNET.Fluent.Slices.SliceRuleDefinition;
using static ArchTests.ArchitectureModel;

namespace ArchTests;

// One enforcing test per '### ' block in Fixtures/rules.md, linked by the [Rule] id (RuleBookTests
// guards the correspondence). These are the reference-graph rules: they read the loaded assembly graph
// (ArchitectureModel.Architecture), unlike the filesystem guards in StructureTests. Today they govern
// the client UI's slice layering; namespaces match folders, so a folder boundary IS a graph boundary.
public class RuleTests
{
    [Rule("Feature slices do not depend on each other")]
    public void FeatureSlicesAreIndependent() =>
        Slices().Matching("ABox.Client.Ui.Features.(*)")
            .Should().NotDependOnEachOther()
            .Check(Architecture);

    [Rule("Core depends on neither features nor screens")]
    public void CoreDependsOnNeitherFeaturesNorScreens() =>
        Types().That().ResideInNamespaceMatching(@"^ABox\.Client\.Ui\.Core")
            .Should().NotDependOnAny(
                Types().That().ResideInNamespaceMatching(@"^ABox\.Client\.Ui\.(Features|Screens)"))
            .Check(Architecture);
}
