// ESM module for the spike's JS needs — hosted inside the demo, the spike no longer owns
// index.html, so it can't drop a <script> tag. Components import this module on demand
// (JS `import('./_content/doc-render/js/doc-render.js')`): BlockMenu for viewport-aware menu
// placement, MermaidView for diagrams (which in turn imports mermaid straight from the CDN, so
// mermaid loads only when a diagram actually renders and the demo's base bundle stays free of
// it; offline CDN → a visible error box, never a throw).

// Position a context menu at a click point so it never cuts off at a viewport edge — the standard
// flip-then-clamp (what floating-ui/Popper and native OS menus do): measure the menu's real size
// after render, open it to the LEFT of the cursor if it would overflow the right edge, ABOVE if it
// would overflow the bottom, then clamp whatever remains into the padded viewport. The menu mounts
// hidden (CSS) so there's no flash at the unflipped spot; this reveals it once placed.
export function placeMenu(el, x, y, pad = 8) {
    if (!el) return;
    const { width: w, height: h } = el.getBoundingClientRect();
    const vw = window.innerWidth, vh = window.innerHeight;
    let left = x + w + pad > vw ? x - w : x;   // would cut out right → flip to the left
    let top = y + h + pad > vh ? y - h : y;    // would cut out bottom → flip up
    left = Math.max(pad, Math.min(left, vw - w - pad));
    top = Math.max(pad, Math.min(top, vh - h - pad));
    el.style.left = left + 'px';
    el.style.top = top + 'px';
    el.style.visibility = 'visible';
    el.focus({ preventScroll: true }); // keydowns land in the menu → Escape closes, Tab reaches items
}

let mermaidPromise;

// Import + initialise mermaid exactly once; subsequent calls reuse the same promise.
function ensureMermaid() {
    mermaidPromise ??= import('https://cdn.jsdelivr.net/npm/mermaid@10/+esm').then(m => {
        const mermaid = m.default;
        mermaid.initialize({
            startOnLoad: false,
            theme: 'neutral',
            securityLevel: 'loose',
            flowchart: { curve: 'basis' },
        });
        return mermaid;
    });
    return mermaidPromise;
}

// Serialise renders through a queue: mermaid v10's render() mutates shared/global DOM state and is
// not safe to run concurrently, so two diagrams painting at once would drop one.
let queue = Promise.resolve();

export function mermaid(el, code) {
    const run = queue.then(() => renderOne(el, code));
    queue = run.catch(() => {}); // keep the chain alive even if one render fails
    return run;
}

async function renderOne(el, code) {
    if (!el) return;
    let mermaid;
    try {
        mermaid = await ensureMermaid();
    } catch {
        el.innerHTML = '<pre class="diagram-err">mermaid.js not loaded (offline?)</pre>';
        return;
    }
    try {
        const id = 'mmd-' + Math.abs(hashCode(code)) + '-' + (el.dataset.seq = (el.dataset.seq | 0) + 1);
        const { svg } = await mermaid.render(id, code);
        el.innerHTML = svg;
    } catch (e) {
        el.innerHTML = '<pre class="diagram-err">diagram error: ' + escapeHtml(e && e.message ? e.message : String(e)) + '</pre>';
    }
}

function hashCode(s) {
    let h = 0;
    for (let i = 0; i < s.length; i++) { h = (h << 5) - h + s.charCodeAt(i); h |= 0; }
    return h;
}

function escapeHtml(s) {
    return s.replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
}
