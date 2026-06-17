# Theming & tokenization gaps

**Status:** findings · **Scope:** `src/ABox.Morph/Theme` + the Morph components/styles · **Owner:** —

This document records gaps found while exploring colour palettes in a throwaway spike (since
discarded). The goal of that exercise: confirm that re-skinning the whole app — background,
surface, text, accent — is a one-file edit. It *mostly* is. This doc captures the specific places
where it **isn't**, so we can close them and make a full reskin genuinely "edit `theme.css`."

Scope note: this is only about **hard-coded colours / missing tokens**. It is not about build,
run, or git friction.

---

## The system is already ~90% tokenized

There is a real token layer in [`Theme/theme.css`](../src/ABox.Morph/Theme/theme.css):

```
--bg --surface --text --text-muted --accent --green --orange --blue
--shadow-dark --shadow-light
--morph-shadow-raised / -raised-sm / -inset      (composed from --shadow-*)
--morph-disabled-opacity
```

Almost every component (`chip`, `stat`, `card`, `panel`, `dial`, `avatar`, `button`) already
reads these via `var()`. That is why each palette in the spike was **one line of variable
overrides** — the happy path works. A grep for hard-coded colours across all component/style CSS
returns hits in **only two files**: `button.css` and `cutout.css`. Everything below is that short
list.

---

## The gaps

### 1. No "text-on-accent" token (hard-coded `#fff`)
[`Components/Button/button.css`](../src/ABox.Morph/Components/Button/button.css) — the primary
button fills with `var(--accent)` but hard-codes its text colour:

```css
.morph-button-primary { background: var(--accent); color: #fff; }
```

A light/white or pale accent makes the label vanish (a "white as primary" scheme needed a manual
override). Several spots also conflate "accent" with "text in the accent colour" — e.g.
`MorphChip` and `MorphStat` use `color: var(--accent)` for their **text**.

**Fix:** add a paired token, e.g. `--on-accent` (text/icon colour to sit on `--accent`), and use
it wherever accent is a *fill*. Keep `--accent` for "accent as text" separately if needed.

### 2. The cut-out floor & bevels are hard-coded (biggest gap)
[`Styles/Cutout/cutout.css`](../src/ABox.Morph/Styles/Cutout/cutout.css) — the floor gradient and
every bevel layer are literal colours, not tokens:

```css
.cutout-floor { background:
    radial-gradient(... rgba(20,10,45,.29) ...),
    linear-gradient(150deg, rgb(102,102,225), rgb(166,121,251)); }   /* purple, fixed */
.cutout-ring  { box-shadow: inset ... rgba(18,8,38,.89) ...; }       /* bevel, fixed */
```

Because none of this is a variable, the cut-out can't follow the theme — re-colouring it requires
overriding `.cutout-floor` by hand. (One *related* symptom — Raised/Inset elements dropped on the
floor reading as a white "glow" — has already been addressed: the floor now re-maps
`--shadow-dark/light` for its nested surfaces. The floor/bevel **colours** are still untokenized.)

**Fix:** tokenize the colours too — at minimum `--cutout-bg` (floor) and a small set of bevel
tokens (or derive the bevel from a single `--cutout-shade`). Then a cut-out re-colours with the
rest of the theme.

### 3. No secondary-accent slot
There is `--accent` plus the status-ish `--green/--orange/--blue`, but **no second brand accent**
(`--accent-2`). Exploring "primary + secondary" colour schemes required inventing one.

**Fix:** add `--accent-2` (and its `--on-accent-2`) as first-class tokens.

### 4. Some text uses `color: inherit`, not the token
[`Components/Card/card.css`](../src/ABox.Morph/Components/Card/card.css) — the card title is
`color: inherit`, so it rides the document's cascaded `color` rather than `var(--text)`.
Overriding the `--text` **variable** on a scope did **not** re-colour titles until `color:
var(--text)` was also set on that scope.

**Fix:** components should read `var(--text)` explicitly (or a theme scope must always set both the
token and `color`). Audit for other `inherit`/default-`color` reliance.

### 5. Shadows are not mode-aware
`--shadow-light` is white and `--shadow-dark` is a warm brown — correct on the light surface, wrong
on a dark one (a dark theme needs a faint light highlight + near-black dark). The neumorphic
shadows are *derived* from these two tokens (good), but there is only **one** set, so dark mode
can't just flip values cleanly.

**Fix:** define a second, dark-tuned shadow pair (or a `[data-theme="dark"]` token block) so the
same components read mode-appropriate shadows.

---

## Net

Closing these five — `--accent-2` + `--on-accent(-2)`, **tokenize the cut-out colours**, replace
`color: inherit` with `var(--text)`, and add a dark-mode token set — makes a full reskin a single
edit to `theme.css`. Each is small and bounded (the same shape as the already-landed cut-out
shadow-token re-map). When done, a whole-app re-theme needs no per-component or per-screen CSS.
