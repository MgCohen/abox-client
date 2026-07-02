---
docType: feature-plan
status: draft
source: PLANS/grouped-demo.md
---

## Summary
<!-- id: 1 -->

**Objective.** Demonstrate the **group wire format** — grouping carried in each block's hidden meta
comment (`<!-- id: N, group: Label -->`). This summary is *ungrouped*, so it renders inline at the
top. Everything below is tagged into groups, which the client surfaces as a tab bar.
**Done.** Tabs render one-per-group; switching a tab swaps the grouped blocks beneath.

## Scope
<!-- id: 2, group: Overview -->

### In scope
- Parse `group:` from the hidden meta comment.
- Bucket same-group blocks into one group, in document order.
- Render the doc's groups as tabs.

### Out of scope
- Persisting which tab was open (needs a stable group id — see findings §3).
- A reorder/move wire op.

## Decisions
<!-- id: 3, group: Overview -->

### Tag value is the label
The `group:` value is used verbatim as the tab label — zero extra wire for v1.

### Grouping is structural
It lives in the doc instance, not in per-user view state.

## Phases
<!-- id: 4, group: Plan -->

### Parse the group tag
<!-- id: 40 -->
status: done

Extend the meta-comment parser to lift `group` out alongside `id`.

### Bucket and render as tabs
<!-- id: 41 -->
status: done

`DocGrouping` buckets blocks; `DocView` drops a single `GroupTabsView`.

### Persist open tab
<!-- id: 42 -->
status: todo
caveat: needs a stable group id

Remember the active tab across reloads.

## Open Questions
<!-- id: 5, group: Plan -->

### Where does the label come from?
<!-- id: 50 -->
lean: tag value for v1, slug + front-matter map later

A stable id would let us remember the open tab and rename in one place.

## Verification
<!-- id: 6, group: Plan -->

Build is warning-free; the parser lifts `group` from the meta line; this very document renders its
Overview / Plan groups as tabs with the Summary inline above them.
