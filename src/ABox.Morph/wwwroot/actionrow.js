// actionrow.js — MorphActionRow's fit engine (docs/action-overflow-research.md).
//
// The converged Priority+ mechanism: JS measurement decides WHICH items fit; markup/CSS render the
// two states; a MorphMenu popover hosts the surplus. The two oscillation killers from Fluent's
// overflowManager are both here:
//   • item widths are CACHED at attach/remeasure time (never re-read from a possibly-hidden
//     element mid-layout), and
//   • the "⋯" trigger's width is ALWAYS reserved whenever anything overflows,
// so the visible-set decision is a pure function of the row's width — hiding items can't feed
// back into it (the row is width-locked to its slot, not content-sized; actionrow.css).
//
// Edge discipline (the same edge-only shape as the app tier's viewport watcher): visibility flips
// land synchronously in JS as data-overflow-hidden attributes (CSS does display:none) — no .NET
// round-trip on the hot path, no flicker; .NET is invoked ONLY when the overflowed set actually
// changes, so Blazor re-renders just the menu contents. The trigger carries no hand-set
// aria-expanded either: the UA maps a popovertarget invoker's expanded state itself.

export function attach(row, dotnet) {
  const state = {
    widths: new Map(), // action id -> cached outer width while measurable
    moreWidth: 0,
    gap: 0, // cached at measure time — keeps the per-resize pass read-light
    lastOverflowed: null, // join(',') signature of the last set .NET was told about
  };

  const more = row.querySelector('[data-overflow-more]');
  const menu = row.querySelector('[data-overflow-menu]');

  const items = () =>
    [...row.querySelectorAll('[data-overflow-item]')].map((el) => ({
      el,
      id: el.dataset.overflowItem,
      pinned: el.hasAttribute('data-overflow-pinned'),
    }));

  // Measure everything while forced measurable (data-overflow-measuring beats the hidden attrs
  // with visibility:hidden, so nothing paints mid-measure). Called at attach and when the item
  // set changes — never per-resize; per-resize reads only the cache.
  function measure() {
    row.setAttribute('data-overflow-measuring', '');
    for (const i of items()) state.widths.set(i.id, i.el.offsetWidth);
    state.moreWidth = more.offsetWidth;
    state.gap = parseFloat(getComputedStyle(row).columnGap) || 0;
    row.removeAttribute('data-overflow-measuring');
  }

  function layout() {
    const avail = row.getBoundingClientRect().width;

    // Attached while the row was display:none (collapsed panel, inactive tab): the cache is all
    // zeros — even the ever-present ⋯ trigger measured 0 — and a zero cache declares everything
    // fitting, painting the real surplus clipped forever. First tick with a real box: re-measure.
    if (avail > 0 && state.moreWidth === 0) measure();

    const all = items();
    const gap = state.gap;
    const width = (id) => state.widths.get(id) ?? 0;

    const total = all.reduce((s, i, n) => s + width(i.id) + (n ? gap : 0), 0);

    let visible;
    if (total <= avail) {
      visible = new Set(all.map((i) => i.id)); // everything fits — no trigger, no reservation
    } else {
      // Reserve the ⋯ trigger, then take items by priority: pinned first (in DOM order), then
      // the rest in DOM order until the first one that doesn't fit — no gap-filling with later
      // smaller items, which would visually reorder the row. Pinned is a PRIORITY, not physics:
      // a pinned action that can't fit the budget collapses too — nothing ever paints clipped.
      // The floor is the ⋯ trigger alone (its slot minimum lives in the host's CSS, e.g.
      // header.css's hosting form).
      let budget = avail - state.moreWidth - gap;
      visible = new Set();
      let used = 0;
      const fits = (i) => used + width(i.id) + (visible.size ? gap : 0) <= budget;
      const take = (i) => {
        used += width(i.id) + (visible.size ? gap : 0);
        visible.add(i.id);
      };
      for (const i of all) if (i.pinned && fits(i)) take(i);
      for (const i of all) {
        if (i.pinned) continue;
        if (!fits(i)) break;
        take(i);
      }
    }

    const overflowed = all.filter((i) => !visible.has(i.id));

    // Growing out of overflow while the menu is open would strand a top-layer popover: its
    // anchor (the trigger) goes display:none and the panel detaches, then empties. Close it
    // BEFORE the flips (the hide steps restore focus to the still-visible trigger), then note
    // whether focus is parked on the vanishing trigger — handed off after the flips, once the
    // target item is actually displayable.
    if (overflowed.length === 0 && menu.matches(':popover-open')) menu.hidePopover();
    const parkedOnMore = overflowed.length === 0 && document.activeElement === more;

    for (const i of all) i.el.toggleAttribute('data-overflow-hidden', !visible.has(i.id));
    more.toggleAttribute('data-overflow-hidden', overflowed.length === 0);

    // Focus never evaporates to <body> (APG): a collapsed-away focused control hands focus to
    // the trigger; a hiding trigger hands it back to the last action (the mirror case).
    if (parkedOnMore && all.length > 0) {
      all[all.length - 1].el.focus();
    } else if (document.activeElement && overflowed.some((i) => i.el === document.activeElement)) {
      more.focus();
    }

    const sig = overflowed.map((i) => i.id).join(',');
    if (sig !== state.lastOverflowed) {
      state.lastOverflowed = sig;
      dotnet.invokeMethodAsync('OnOverflowChanged', overflowed.map((i) => i.id));
    }
  }

  // Synchronous on purpose: ResizeObserver callbacks run in the frame's rendering steps BEFORE
  // paint, so flipping visibility here paints atomically with the new size. Deferring to rAF
  // (the spike's first cut) pushed the flip to the NEXT frame — one visible frame of stale
  // layout per drag step. No feedback loop risk: the row is width-locked to its slot, so hiding
  // children never resizes the observed box.
  const ro = new ResizeObserver(layout);
  ro.observe(row);

  measure();
  layout();

  return {
    // Blazor calls this when the action set changes (items added/removed) — the explicit
    // re-measure hook the FluentOverflow issue tracker says you need.
    remeasure() {
      measure();
      layout();
    },
    dispose() {
      ro.disconnect();
    },
  };
}
