// Viewport band watcher for ViewportProvider (Core/Viewport). THE definition of the band edges —
// 600 / 960 — mirroring the shell's @media convention. (MorphGrid's container-query steps are
// deliberately different: content-driven 900/640/420 against the grid's own box, not the
// viewport.) Invokes .NET only when the BAND changes, never per resize event.
const COMPACT_MAX = 600;
const MEDIUM_MAX = 960;

const compact = matchMedia(`(max-width: ${COMPACT_MAX}px)`);
const medium = matchMedia(`(max-width: ${MEDIUM_MAX}px)`);

const band = () => (compact.matches ? 'compact' : medium.matches ? 'medium' : 'wide');

const watchers = new Map();
let nextId = 0;

// Register a watcher; returns { id, band }. The dotnet ref's OnBandChanged(band) fires only on
// actual band transitions.
export function watch(dotnet) {
    const state = { last: band(), onChange: null };
    state.onChange = () => {
        const next = band();
        if (next === state.last) return;
        state.last = next;
        dotnet.invokeMethodAsync('OnBandChanged', next);
    };
    compact.addEventListener('change', state.onChange);
    medium.addEventListener('change', state.onChange);
    const id = ++nextId;
    watchers.set(id, state);
    return { id, band: state.last };
}

export function unwatch(id) {
    const state = watchers.get(id);
    if (!state) return;
    compact.removeEventListener('change', state.onChange);
    medium.removeEventListener('change', state.onChange);
    watchers.delete(id);
}
