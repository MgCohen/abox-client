namespace ArchTests;

// One enforcing test per block in Fixtures/rules.md, linked by the [Rule] id. The header carries the
// rule + its rationale; this carries the executable assertion. RuleBookTests keeps them in sync.
//
// EMPTY skeleton — the reference-graph (layer-dependency) assertions return when this workspace grows
// layers. To add one: append a '### <name>' block to Fixtures/rules.md, then a method here:
//
//     [Rule("<name>")]
//     public void SomeAssertion() =>
//         Types().That().Are(from.Types).Should().NotDependOnAny(to.Types).Check(Architecture);
//
// (bring back `using ArchUnitNET.xUnit;`, `using static ArchUnitNET.Fluent.ArchRuleDefinition;`, and
//  `using static ArchTests.ArchitectureModel;` with the first rule.)
public class RuleTests
{
}
