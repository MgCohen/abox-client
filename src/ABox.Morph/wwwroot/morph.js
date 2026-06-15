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

// --- Interactive knob (MorphKnob) ----------------------------------------------------
// The one control with no native element, so the parts C# can't do live here: turning a
// pointer position into a 0..1 fraction around the knob centre, and swallowing the keys
// that would otherwise scroll the page. Blazor still owns value mapping (Min/Max/Step),
// appearance, ARIA, and disabled state — JS only reports intent back through `dotNet`.
//
// Geometry: a 270° sweep with the dead zone at the bottom — 0 at 7:30 (-135° from 12
// o'clock), 1 at 4:30 (+135°), measured clockwise. Matches MorphKnob's arc + indicator.
const KNOB_SWEEP = 270;
const KNOB_START = -135;

function knobFraction(el, clientX, clientY) {
    const r = el.getBoundingClientRect();
    const cx = r.left + r.width / 2;
    const cy = r.top + r.height / 2;
    const deg = Math.atan2(clientX - cx, cy - clientY) * 180 / Math.PI; // clockwise from 12 o'clock
    return Math.max(0, Math.min(1, (deg - KNOB_START) / KNOB_SWEEP));
}

export function initKnob(el, dotNet) {
    let dragging = false;

    const report = (e) => dotNet.invokeMethodAsync("SetFraction", knobFraction(el, e.clientX, e.clientY));

    const onDown = (e) => {
        if (e.button !== 0) return;
        dragging = true;
        el.setPointerCapture?.(e.pointerId);
        el.focus();
        report(e);
    };
    const onMove = (e) => { if (dragging) { e.preventDefault(); report(e); } };
    const onUp = (e) => {
        if (!dragging) return;
        dragging = false;
        el.releasePointerCapture?.(e.pointerId);
    };

    // Arrow / Home / End / PageUp-Down: step in C#, but preventDefault here so the page
    // doesn't scroll (KeyboardEventArgs can't preventDefault, and doing it for every key
    // would break Tab traversal — so it's scoped to the keys the knob actually consumes).
    const onKey = (e) => {
        switch (e.key) {
            case "ArrowRight": case "ArrowUp": dotNet.invokeMethodAsync("StepBy", 1); break;
            case "ArrowLeft": case "ArrowDown": dotNet.invokeMethodAsync("StepBy", -1); break;
            case "PageUp": dotNet.invokeMethodAsync("StepBy", 10); break;
            case "PageDown": dotNet.invokeMethodAsync("StepBy", -10); break;
            case "Home": dotNet.invokeMethodAsync("StepToEnd", false); break;
            case "End": dotNet.invokeMethodAsync("StepToEnd", true); break;
            default: return;
        }
        e.preventDefault();
    };

    el.addEventListener("pointerdown", onDown);
    el.addEventListener("pointermove", onMove);
    el.addEventListener("pointerup", onUp);
    el.addEventListener("pointercancel", onUp);
    el.addEventListener("keydown", onKey);

    // Returned to C# as an IJSObjectReference; its dispose() is called on component teardown.
    return {
        dispose() {
            el.removeEventListener("pointerdown", onDown);
            el.removeEventListener("pointermove", onMove);
            el.removeEventListener("pointerup", onUp);
            el.removeEventListener("pointercancel", onUp);
            el.removeEventListener("keydown", onKey);
        }
    };
}
