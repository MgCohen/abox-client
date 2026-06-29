// Tiny interop for renders that need a JS library. Spike-only: mermaid is loaded in index.html
// (global `mermaid`); this just drives it from the Blazor MermaidView component.
window.docRender = {
    _mermaidReady: false,
    _queue: Promise.resolve(),

    ensureMermaid() {
        if (!window.mermaid) return false;
        if (!this._mermaidReady) {
            window.mermaid.initialize({
                startOnLoad: false,
                theme: 'neutral',
                securityLevel: 'loose',
                flowchart: { curve: 'basis' },
            });
            this._mermaidReady = true;
        }
        return true;
    },

    // Render mermaid `code` into `el` (an ElementReference passed from Blazor). Calls are serialized
    // through a queue: mermaid v10's render() mutates shared/global DOM state and is not safe to run
    // concurrently, so two diagrams painting at once would drop one. Degrades to a visible error box
    // rather than throwing back across the interop boundary.
    mermaid(el, code) {
        const run = this._queue.then(() => this._renderOne(el, code));
        this._queue = run.catch(() => {}); // keep the chain alive even if one render fails
        return run;
    },

    async _renderOne(el, code) {
        if (!el) return;
        if (!this.ensureMermaid()) {
            el.innerHTML = '<pre class="diagram-err">mermaid.js not loaded (offline?)</pre>';
            return;
        }
        try {
            const id = 'mmd-' + Math.abs(hashCode(code)) + '-' + (el.dataset.seq = (el.dataset.seq | 0) + 1);
            const { svg } = await window.mermaid.render(id, code);
            el.innerHTML = svg;
        } catch (e) {
            el.innerHTML = '<pre class="diagram-err">diagram error: ' + escapeHtml(e && e.message ? e.message : String(e)) + '</pre>';
        }
    },
};

function hashCode(s) {
    let h = 0;
    for (let i = 0; i < s.length; i++) { h = (h << 5) - h + s.charCodeAt(i); h |= 0; }
    return h;
}

function escapeHtml(s) {
    return s.replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
}
