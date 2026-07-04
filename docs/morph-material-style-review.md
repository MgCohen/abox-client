# Morph material × style — post-implementation review & action plan

> **Historical.** Reviews the since-reversed matrix refactor (shared enum + `EnsureStyle` catalog). Current model: per-material tokens — see `morph-per-material-styles-plan.md`.

**Reviewed:** branch `claude/pr-42-branch-umldao` (PR #44), the material × style refactor —
phases 1–3 + steps 4 (cell decouple) and 5 (per-material tempo).
**Method:** thermo-nuclear code-quality pass, three parallel reviewers (C#/Razor API,
CSS layer separation, tests/demo/docs fidelity), each grounded in
`docs/morph-material-style-proposal.md` and cross-checked by hand against the code.
**Date:** 2026-06-30.

---

## Verdict — the three questions you asked

**1. Did it follow the plan?** **Yes — precisely.** The canonical decision (§5.1: the
*(material, style) cell* is the unit, the style *name* is a non-load-bearing registry key, cells
are disjoint peers) is implemented exactly. Step 5's resolver (§7.1: per-material override →
style default → fail-loud) matches the spec line for line. The engine stayed material/style-blind
(`MorphShape.Material` is purely additive to the class string; `MorphStageBase`/`MorphLayout` carry
zero material awareness). The catalog is fail-loud as designed.

**2. Is the implementation good, now that we can see it?** **Yes.** It's disciplined and boring in
the good way: small files (largest touched library file is 208 lines, mostly an unrelated disposal
hardening), no spaghetti, no magic, no silent fallbacks. The slash-vs-dash key convention
(`glass/raised` tempo key vs `glass-raised` cell class) is sound and tested. `AddMaterialTransition`
earns its keep (it re-keys a transition so one material can override tempo while every other still
falls through). Test coverage hits the load-bearing invariants with real behavioral assertions
(`Assert.Same` fallback, override-prefers, throw-when-neither, end-to-end DI).

**3. Did we keep the layer separation we wanted — anything drift?** **The separation is clean.**
Verified directly: **zero** compound `.mat-*.neu-*` selectors, **zero** cross-cell references,
**zero** shared base classes in the CSS. Every `!important` (5) is inside a reduced-motion guard.
The three token tiers hold; dark mode is a pure token swap with no per-component dark CSS. The
cutout asymmetry (neutral `.morph-cutout` structure + per-cell floor/ring re-skin) is implemented
as specified, and `.glass-cutout` correctly has no `::before` ring (that's neu-only). The L1
≥2-readers rule is honoured: `--surface-fill` and `--surface-blur` are each read by both glass
cells; single-consumer glass inputs stay palette-direct.

**The one real drift is documentation, not structure:** a checked-in XML doc comment still
describes the *rejected* compound-override model that this whole refactor exists to kill. Fix that
before merge. Everything else below is low-priority cleanup.

**No BLOCKERs. No MAJOR structural regressions. The branch is mergeable once A1 is fixed.**

---

## Action plan

Ranked by priority. Each item: **What → Why → Fix → Expectation**.

### A1 — Stale `.mat-glass.neu-*` comment in the file that *defines* Glass · do before merge
- **What:** `src/ABox.Morph/Material/GlassMaterial.cs:8` — the class summary says glass's look/motion
  "live in `Material/mat-glass.css` (scoped `.mat-glass.neu-*`), re-skinning the same style
  components."
- **Why:** That `.mat-glass.neu-*` compound override is exactly the pre-step-4 model the refactor
  dissolved (M2 in the proposal's "already fixed" list). It's the **one place in shipped source**
  that still asserts the anti-pattern the feature was built to remove — and it's in the authoritative
  type doc for the material. Both the CSS and the docs reviewers flagged it independently. A future
  reader auditing "is glass an override of neu?" gets the wrong answer from the most trustworthy spot.
- **Fix:** Replace "(scoped `.mat-glass.neu-*`)" with "(cells `.glass-raised` / `.glass-cutout`,
  disjoint peers of `.neu-*`)".
- **Expectation:** No checked-in comment references the compound model. Grep for `mat-glass.neu`
  and `neu-\*` in `*.cs`/`*.css` returns only prose that says the pattern is *not* used.

### A2 — `morph-systems-overview.md` front matter contradicts its own body on what shipped
- **What:** `docs/morph-systems-overview.md:9-10` says the inventory covers "phases 1–3 + step 4"
  and that "the only material-axis item still unbuilt is the optional per-material timing override";
  `:53` still calls Neumorphic "the one (implicit) look today"; `:68-69` calls the depth-token
  relocation "the remaining migration step." But §8 of the same doc (and the proposal) correctly
  mark per-material timing **shipped**, and proposal §9 reframes the token/file relocation as an
  *optional later tidy, not a correctness step*.
- **Why:** The doc's summary is stale relative to its own §8 and to the code. Anyone reading the top
  of the overview is told step 5 is unbuilt and a migration is outstanding — both false.
- **Fix:** Update `:9-10` to "phases 1–3 + steps 4–5 (per-material timing shipped)"; drop "still
  unbuilt"; reword `:68-69` to "optional later tidy (proposal §9)"; refresh `:53`.
- **Expectation:** The overview's header, §8, and the proposal agree: material axis + both steps
  shipped; remaining items are explicitly optional.

### A3 — Rename `CssClass()` → `MaterialClass()` (or `RoleClass()`)
- **What:** `src/ABox.Morph/Material/MorphMaterial.cs:58` — `CssClass()` returns `mat-neu` (the
  Tier-2 role-token host class), one token away from `CellClass()` at `:51` which returns
  `neu-raised` (the Tier-3 cell). Two collision-adjacent names for structurally different strings at
  different layers; `MorphShape` already consumes it as `MaterialClass`.
- **Why:** A reader scanning `MorphShape` (`Material.CssClass()`) vs a style component
  (`ResolvedMaterial.CellClass(...)`) has to stop and disambiguate. "CssClass" is also the vaguest
  possible name — everything here is a CSS class.
- **Fix:** Rename to `MaterialClass()`; it's an `internal` extension in one namespace — a safe,
  mechanical rename. Leaves `CellClass` / `MaterialClass` / `TransitionKey` reading as the three
  distinct concepts they are.
- **Expectation:** No two public derivations differ by a single token; the name states the layer.

### A4 — Two small test gaps on the step-5 contract
- **What:** (a) The end-to-end DI test for `AddMaterialTransition` passes a transition whose `Name`
  is already `"raised"`, so it never proves the re-key derives the style from `transition.Name`
  (`ServiceCollectionExtensions.cs:28`) — a wrong `Name` would silently key the override to the
  wrong style. (b) The slash/dash non-collision is proven only by two separate literal-string tests,
  never by a direct invariant assertion.
- **Why:** (a) guards a subtle API contract (the style identity comes from the transition's own
  `Name`); (b) makes the "cell class and tempo key never collide" rule an explicit named guard
  rather than an incidental consequence of two literals.
- **Fix:** (a) Add a case asserting an override registered via `AddMaterialTransition` lands on the
  style matching its `Name`. (b) Add `Assert.NotEqual(m.CellClass(s), m.TransitionKey(s))` across the
  materials/styles.
- **Expectation:** The two invariants step 5 depends on each have a test that fails if the rule
  breaks, not just if a literal changes.

### A5 — Pre-existing: `cutout-floor` double-stamps the caller's `Class` · decide, don't rush
- **What:** `src/ABox.Morph/Styles/Cutout/MorphCutout.razor:10` applies the consumer's `Class` to
  **both** the host `.morph-item` (line 9, correct) and the inner `.cutout-floor` div (line 10).
  A caller passing `Class="card"` lands `card` on both. **Pre-existing** — unchanged by this branch.
- **Why:** A consumer layout/utility class (`grid`, a width, a margin) silently bleeds onto an
  internal structural node it was never meant to touch — surprising, hard-to-trace CSS. It also
  muddies the otherwise-clean "host carries cell + material + caller class" contract this PR
  establishes.
- **Fix:** Drop `{Class}` from the inner div (`<div class="cutout-floor">`). **First** grep the demo
  + any consumer CSS for a rule that targets `.cutout-floor.<something-a-caller-passes>`; if one
  exists, that reliance is the actual bug and should be made explicit. Out of scope for this PR — do
  it as a deliberate follow-up.
- **Expectation:** The caller's `Class` lands on the host only; the floor carries only structural
  classes.

### A6 — Pre-existing: Cutout animates only enter/exit, not flatten/pre/rise · note, likely out of scope
- **What:** `src/ABox.Morph/Styles/Cutout/cutout.css:137-173` — the neutral `.morph-cutout` aperture
  motion wires `[data-phase="enter"]` and `[data-phase="exit"]` only. Raised/Inset/glass-raised cover
  all five phases. On the **Rising route** (async-load / recovery: Pre→Rising) a cutout would snap
  open with no aperture ramp. **Pre-existing** (the branch only renamed `.neu-cutout` → `.morph-cutout`
  on these selectors) and **symmetric** across materials, so it is not a layering defect or a
  regression.
- **Why:** It's the one place the proposal's "every phase the engine drives must be covered" rule
  (§7c) isn't met. Worth a deliberate yes/no rather than leaving it implicit.
- **Fix (if you choose to):** Add `flatten`/`pre`/`rise` rules to the neutral `.morph-cutout`
  structure (correctly material-neutral there, so it stays one place). Otherwise, document that
  Cutout intentionally snaps on the Rising route.
- **Expectation:** A recorded decision, not an accidental gap.

### A7 — Trivial: pin the fail-loud diagnostic ordering with a comment
- **What:** Each style component computes `Options.Resolve(material, style).Vars` in markup *and*
  asserts the pair via `EnsureStyle` in `OnParametersSet`. For an invalid pair, which error the dev
  sees depends on render ordering (`OnParametersSet` wins today, so the good catalog message shows).
- **Why:** Two fail-loud paths for one invariant, coupled only by implicit lifecycle order.
- **Fix:** One-line comment on `EnsureStyle` noting it must precede the render so it owns the
  diagnostic. (Not worth restructuring — see below.)
- **Expectation:** The ordering dependence is documented, not silent.

---

## Explicitly fine — do not re-litigate

- **The resolve+stamp triplet across the 3 style components is plan-sanctioned, not new
  copy-paste.** On `main` each component already repeated `Class="neu-{style} {Class}"
  Vars="Resolve({Style}.Name).Vars"`; the branch only swapped the hardcoded prefix for
  `CellClass(...)` and added the cascade/override/EnsureStyle plumbing. §5.1 makes the *cell* the
  unit and the proposal explicitly puts resolution "in the style components." Keeping them as
  disjoint peers is correct.
- **A `MorphStyleBase` to delete the triplication was considered and rejected.** It would remove
  ~12 duplicated lines × 3, but it reintroduces a shared "style is the unit" base — the exact model
  §5.1 deliberately deleted. The duplication is the honest, documented cost of the peer model (§10).
  Not worth trading the clean peer story for an inheritance hop. Leave it.
- **glass-raised's content-reveal duplication of neu-raised is intended** (§10 honest duplication),
  and it's byte-for-byte faithful — not drifted.
- **The per-instance tempo override and cross-material morph are correctly out of scope** and the
  proposal is honest about it; the resolver is shaped to accept the per-instance source later.

---

## Suggested sequencing

1. **A1** (one line) — before merge; it's the only finding that contradicts the design in shipped source.
2. **A2, A3, A7** — quick cleanups, batch into one "review polish" commit.
3. **A4** — fold the two tests into the same polish commit.
4. **A5, A6** — pre-existing; file as follow-ups with the decision recorded, don't block this PR.
