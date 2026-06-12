export function prefersReducedMotion() {
    return window.matchMedia("(prefers-reduced-motion: reduce)").matches;
}

export function waitForAnimations(el) {
    return new Promise((resolve) => requestAnimationFrame(() => {
        const anims = el.getAnimations({ subtree: true }).filter((a) =>
            a.effect?.getComputedTiming().iterations !== Infinity &&
            a.effect?.target?.closest?.(".morph-item, [data-morph-key]"));
        resolve(Promise.all(anims.map((a) => a.finished)));
    }));
}

// --- Layout transition (MorphLayout) -------------------------------------------------
// Two dumb geometry primitives, the only thing C#/CSS cannot express. Blazor owns
// structure and appearance; JS only reads live rects and plays a transform. Rects are
// returned container-relative (left/top minus the container's box) so the same numbers
// drive both the FLIP delta (translation-invariant) and a leaver's absolute pin in C#.
// FLIP transforms are caught by waitForAnimations above via the [data-morph-key] hosts.

export function measureRects(container) {
    const c = container.getBoundingClientRect();
    const rects = {};
    for (const el of container.querySelectorAll("[data-morph-key]")) {
        const r = el.getBoundingClientRect();
        rects[el.dataset.morphKey] = { left: r.left - c.left, top: r.top - c.top, width: r.width, height: r.height };
    }
    return rects;
}

export function playFlip(container, first, durMs, ease) {
    const c = container.getBoundingClientRect();
    for (const el of container.querySelectorAll("[data-morph-key]")) {
        const f = first[el.dataset.morphKey];
        if (!f) continue;                                       // enterer — no FIRST; CSS owns its appearance
        el.getAnimations().forEach((a) => { if (a.id === "morph-flip") a.cancel(); }); // redirect prior FLIP only
        const r = el.getBoundingClientRect();
        const l = { left: r.left - c.left, top: r.top - c.top, width: r.width, height: r.height };
        const dx = f.left - l.left, dy = f.top - l.top;
        const sx = l.width ? f.width / l.width : 1;
        const sy = l.height ? f.height / l.height : 1;
        const moved = Math.abs(dx) > 0.5 || Math.abs(dy) > 0.5;
        const resized = Math.abs(sx - 1) > 0.01 || Math.abs(sy - 1) > 0.01;
        if (!moved && !resized) continue;                       // survivor that didn't move, or a leaver pinned at FIRST — skip
        const a = el.animate(
            [{ transform: `translate(${dx}px,${dy}px) scale(${sx},${sy})`, transformOrigin: "top left" },
             { transform: "none", transformOrigin: "top left" }],
            { duration: durMs, easing: ease });
        a.id = "morph-flip";                                    // tag so the next interrupt cancels only this, never a CSS keyframe
    }
}
