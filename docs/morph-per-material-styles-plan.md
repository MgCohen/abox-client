# Morph: Per-Material Styles — Action Plan

**Status:** implemented. The open decision in §11 was taken as its default — **fully per-material**,
no cross-material re-skin seam; "re-theme a subtree" is covered by the default-style cascade
(`MorphStyleScope`, §4.4). **Supersedes** `docs/morph-material-style-proposal.md` (the "Material × Style
matrix" model). That proposal shipped in full; this plan deliberately *reverses* two of its resolved
decisions — the shared closed `MorphStyle` enum (§8/§12) and the sparse (material × style) catalog
(§5.2) — for the reasons in §2. The old doc stays as the record of how we got here; this one owns the
go-forward model.

---

## 1. What we're changing — matrix → tree

Today a surface is a **grid**: one shared `MorphStyle { Raised, Inset, Cutout }` enum is the style
axis, every material declares which of those shared styles it offers, and a `(material, style)`
catalog with `EnsureStyle` fail-loud validates the pairs. The demo's Styles tab renders it as a
literal matrix with holes (glass has no Inset).

We're replacing that grid with a **tree**:

```
Material  (neu / glass / …)        ← a substrate + a namespace of its OWN styles
   └─ Style  (neu: raised/inset/cutout · glass: floaty/deep · …)
```

Each **material owns its own free-form style vocabulary.** Styles do **not** have to match across
materials and there is no shared style enum. Neu keeps `Raised / Inset / Cutout`; Glass gets its own
honest names (`Floaty`, `Deep`, whatever we design); a future material owns whatever it wants. A style
belongs to exactly one material, so **a style implies its material** — there is no independent
"material × style" pair to validate.

## 2. Why

- **The matrix forced a neumorphic vocabulary.** The only reason `Raised`/`Inset`/`Cutout` had to be
  a shared cross-material axis was so a material scope could re-skin the same markup. That's what made
  "raised" (a neu bevel) and "inset" (a neu well) pose as universal roles. `MorphInset` is the tell:
  Glass doesn't offer Inset, so `<MorphInset Material="Glass">` **throws at runtime** — a top-level
  component that silently means "neumorphic only." Drop the shared axis and styles are free to be
  named for what they actually are in their own material.
- **Illegal states become unrepresentable.** With a shared enum you can *ask* for `(Glass, Inset)` and
  get a runtime throw. With per-material styles you can only name a style that exists — the whole
  `EnsureStyle` / catalog / fail-loud layer stops being necessary.
- **It's simpler, and deletes machinery.** Gone: the `MorphStyle` enum, the `(material, style)`
  catalog + `EnsureStyle`, the `Resolve(material, style)` matrix indirection, and the per-material
  tempo-override registry (a style already *is* per-material, so it just carries its own tempo).
- **It's honest about growth.** "Each material grows its own styles" is the real mental model; the
  matrix pretended materials share a style set they don't.
- **The hard 90% is already done.** The old refactor made every `(material, style)` **cell** a fully
  independent peer — own class, own look, own motion, never referencing another — and declared the
  style *name* non-load-bearing (its own words: "rename it to 'banana' … the logic is unchanged").
  Per-material styles is the one step that decision stopped short of, not a rewrite.

## 3. The model

- **Material** = a substrate (shared base look/behaviour + a Tier-2 token vocabulary, e.g. glass's
  blur/tint that all its styles build on) **plus a namespace of its own styles**.
- **Style** = a self-contained treatment within a material. It bundles: a name, its material, its
  look (a CSS cell class), and its **motion** (enter/exit transition + keyframes). Nothing about a
  style is shared with another material's style.
- **Addressing a surface = pick a style.** The material is implied by the style, so the call site has
  **one axis, not two** — you write the style, not "(material, style)".

### 4. Rulings (the decisions this plan makes)

1. **No shared style enum.** Styles are identified by **tokens** (static objects), grouped by
   material. `MorphStyle` becomes a record (the token), not an enum of names.
2. **The style token owns look + motion + material.** No external `(material, style)` resolution; a
   style resolves itself. Per-material tempo overrides disappear — each style states its own tempo.
3. **`MorphSurface Style="@token"` is the single surface entry point.** The style-named components
   (`MorphRaised` / `MorphInset` / `MorphCutout`) are removed; `MorphSurface` stamps the token's
   classes/vars directly onto the `MorphShape` host.
4. **Material scope → default-style cascade.** `MorphMaterialScope` (which cascaded a *material* to
   re-skin shared styles) is replaced by a cascade of a **default style token**. "Theme this subtree"
   becomes "these surfaces default to this style" — re-themeable by swapping one token, without any
   shared-role requirement. Surfaces with no explicit `Style` use the cascaded default (else a
   library default, neu's raised).
5. **Composite interactive components are material-specific.** A control that composes *multiple*
   styles with interaction — e.g. a button that is raised at rest and inset on press — is built on
   one material's idioms (neu's raised↔inset). It doesn't magically map across materials, because the
   target material may not have those roles (glass has no inset). For now such components
   (`MorphButton`, `MorphCard`'s chrome) are **neumorphic-based**; a glass equivalent, if ever needed,
   is its own component in glass's idiom. This is honest — a neu button and a glass button *are*
   different things — and matches reality (glass currently ships only static surface styles).
6. **The engine stays untouched.** FLIP, the phase machine, `MorphSequence`, `TransitionDefinition`
   var injection, and the `MorphShape` host seam are unchanged — they already read only `.morph-item`
   geometry and injected CSS vars, never the material or style. Adding/removing styles is CSS + a
   token; no engine code moves.

## 5. API shape (sketch)

```csharp
// A style is self-contained: its material, its name, its cell class, its motion.
public sealed record MorphStyle(
    MorphMaterial Material,
    string Name,
    string CellClass,              // e.g. "neu-raised", "glass-floaty" — the Tier-3 impl class
    MorphTransition Transition);   // this style's own durations/eases/keyframe hooks

// Each material exposes its own styles as a namespace of tokens.
public static class Neu
{
    public static readonly MorphStyle Raised = new(MorphMaterial.Neumorphic, "raised", "neu-raised", /*…*/);
    public static readonly MorphStyle Inset  = new(MorphMaterial.Neumorphic, "inset",  "neu-inset",  /*…*/);
    public static readonly MorphStyle Cutout = new(MorphMaterial.Neumorphic, "cutout", "neu-cutout", /*…*/);
}

public static class Glass
{
    public static readonly MorphStyle Floaty = new(MorphMaterial.Glass, "floaty", "glass-floaty", /*…*/);
    public static readonly MorphStyle Deep   = new(MorphMaterial.Glass, "deep",   "glass-deep",   /*…*/);
}
```

```razor
@* One axis — the style implies its material *@
<MorphSurface Style="@Glass.Floaty">…</MorphSurface>
<MorphSurface Style="@Neu.Raised">…</MorphSurface>

@* "Theme a subtree" = cascade a default style; surfaces with no Style use it *@
<MorphStyleScope Default="@Glass.Deep">
    <MorphSurface>…</MorphSurface>   @* renders glass-deep *@
    <MorphSurface Style="@Glass.Floaty">…</MorphSurface>   @* local override *@
</MorphStyleScope>
```

`MorphSurface` resolves the token (explicit `Style` → cascaded default → library default) and stamps
onto the `MorphShape` host: the material's `.mat-{name}` token class (Tier-2) + the style's own
`CellClass` (Tier-3) + the transition's vars. Exactly the two additive classes the host carries today
— nothing new for the engine to read.

## 6. What changes in the code

**Deleted**
- `Surface/MorphStyle.cs` (the enum) → replaced by the `MorphStyle` record token.
- `Material/MaterialCatalogEntry.cs`, the catalog, `MorphOptions.EnsureStyle` (illegal pairs are now
  unrepresentable — nothing to validate).
- `Options.Resolve(material, style)` matrix lookup + `AddMaterialTransition` / composite tempo keys
  (a style owns its transition).
- `Styles/{Raised,Inset,Cutout}/Morph*.razor` (the style-named components) → folded into `MorphSurface`.
- `Material/MorphMaterialScope.razor` → replaced by `MorphStyleScope` (default-style cascade).

**Stays (unchanged or lightly touched)**
- `Engine/MorphShape.razor`, the FLIP engine, `MorphStageBase`, `MorphSequence`,
  `TransitionDefinition` var injection — untouched (ruling §4.6).
- The **cell CSS**: `.neu-raised` / `.glass-*` stay as-is; new styles add new cells. The `.mat-{name}`
  Tier-2 token classes stay. Per-cell reduced-motion guards stay (each new style must carry one).
- `MorphMaterial` enum stays (materials are still a closed first-party set) — but it's now just the
  substrate identity + Tier-2 token owner, not half of a validated pair.

## 7. Demo / gallery

- The **Styles tab becomes per-material** — iterate `materials → that material's styles`, each
  rendered live. No empty cells, no matrix. (Ties into the "gallery of explorations" work: this can be
  the **Materials** exploration card.)
- **Prove the model, don't just rename it:** ship at least one genuinely new glass style
  (`Glass.Floaty` and/or `Glass.Deep`) that has no neu counterpart, so the gallery visibly shows
  materials with *different* style sets — the whole point.

## 8. Migration (phased, each independently shippable)

1. **Introduce the token model behind a dual API.** Add the `MorphStyle` record + `Neu.*` tokens
   mirroring today's neu styles; teach `MorphSurface` to accept a token *and* keep the old enum path
   working. No visual change, no call-site churn yet.
2. **Sweep call sites to tokens.** Replace `MorphRaised`/`MorphInset`/`MorphCutout` and
   `Style="MorphStyle.X"` across the demo (and any consumer) with `MorphSurface Style="@Neu.X"`.
   Mechanical; visual baseline must stay byte-identical.
3. **Remove the shared axis.** Delete the enum, the style-named components, the catalog/`EnsureStyle`,
   and the `Resolve(material, style)` matrix + `AddMaterialTransition`. Styles now carry their own
   transition.
4. **Default-style cascade.** Replace `MorphMaterialScope` with `MorphStyleScope`; point the few
   scope users at it.
5. **Grow glass.** Add `Glass.Floaty`/`Glass.Deep` cells (look + motion + reduced-motion guard) and
   the per-material gallery. This is where the model earns its keep.
6. **Verify** (§10).

Phases 1–2 are safe/no-op visually; the model actually flips at phase 3.

## 9. Trade-offs / risks (honest)

- **Loss of cross-material re-skin of identical markup.** Swapping a material scope no longer
  re-skins the same styles (there's no shared "raised" for both). **Mitigation:** the default-style
  cascade (§4.4) preserves "re-theme a subtree" — you cascade a concrete style token instead of a
  material, so the *content* markup is unchanged and only the default style token swaps. What you
  genuinely lose is auto-mapping a *named* style (raised) across materials, which was already leaky
  (glass omits inset, needs texture behind it — a real neu→glass flip never worked cleanly anyway; the
  old proposal itself flagged material-to-material morphs as snap-only in §7.2).
- **Composite interactive components go material-specific (§4.5).** `MorphButton`'s raised↔inset press
  is a neu idiom; it stays neumorphic-based. Acceptable now (glass has no interactive controls); a
  glass control is a future, separate component in glass's own idiom.
- **Migration churn.** `MorphRaised`/`MorphInset` are used across most demo pages. The phase-1 dual
  API keeps it a mechanical, low-risk sweep; the visual baseline (`morph-layout.spec.mjs` /
  `/styles` stills) must be byte-for-byte unchanged through phases 1–2.
- **`MorphStyle` name reuse.** Repurposing the identifier from enum → record is a clean break but a
  compile-wide rename; the dual-API phase absorbs it.

## 10. Verification

- **Byte-identical existing surfaces** through phases 1–2: Playwright stills on `/styles` (light +
  dark) and `/glass`, plus the `morph-layout.spec.mjs` visual baseline — no diff.
- **Motion probe** after phase 3: enter/exit/flatten/rise still fire and settle clean for neu and
  glass (the engine seams are untouched, so this is a regression guard, not new behavior).
- **New glass style** renders in the per-material gallery with a working reduced-motion guard.
- `dotnet build` warning-free; `dotnet test` (incl. the material tests, which shrink — the catalog
  ones go away) green.

## 11. Open decision (confirm before phase 3)

One thing to lock before we remove the shared axis: **do we want to keep *any* cross-material re-skin
seam?** This plan says **no** — go fully per-material, and cover "re-theme a subtree" with the
default-style cascade (§4.4). If instead you want a genuine "flip this screen neu↔glass with the same
style names" capability, we keep a thin shared-role alias layer and this plan changes shape. Default
position: **fully per-material.**
