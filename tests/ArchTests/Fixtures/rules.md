# Architecture rules

The rule book. Each `### ` header **is** a rule, stated as the constraint itself, and is the **single
source of truth** for it; a `[Rule("<header>")]` test in this project enforces it, and `RuleBookTests`
fails the build if a header has no test or a test cites no header. The bullets under a rule carry its
rationale. To add a rule: append a `### ` block here and its tagged test in `RuleTests.cs` or
`StructureTests.cs`. Categories are resolved to types by namespace convention in `ArchitectureModel`.

No rules are declared yet — this is the base harness, ported 1-1 from the orchestrator repo with its
RemoteAgents-specific rules removed. The reference-graph (layer-dependency) and structure rules return as
this workspace grows the code they govern (contracts pulled in, a shell + component libraries, real
layers). The parity guard keeps an empty rule book honest: zero headers, zero tests, green.

---
