namespace ArchTests;

// Physical-placement guard: reads the project folders on disk (SourceTree), not the loaded assembly
// graph, so it catches a stray project the moment it lands — even uncompiled or arch-excluded code
// (Web, Morph). Namespace-matches-folder is enforced separately by IDE0130 at compile time.
//
// EMPTY skeleton — the placement and build-output assertions return with the structure they govern.
// SourceTree already exposes the bases (ProjectTopSegments, HasTopSegment, StrayBuildOutput). To add one:
// append a '### <name>' block to Fixtures/rules.md, then a [Rule("<name>")] method here that asserts over
// SourceTree (and ArchitectureModel.AgreedHomeFolders / PendingEvictionFolders for placement).
public class StructureTests
{
}
