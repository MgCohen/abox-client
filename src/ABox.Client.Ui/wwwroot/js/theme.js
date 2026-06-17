// Theme mode persistence + application. The pre-paint <script> in each head sets the initial
// data-theme before the app boots; this module owns it once the app is running. Modes: the stored
// value is 'light' | 'dark' | 'system' (default 'system'); the *effective* theme is light or dark.
const KEY = 'abox-theme';
const mq = matchMedia('(prefers-color-scheme: dark)');

function effective(mode) {
    return mode === 'dark' || (mode === 'system' && mq.matches) ? 'dark' : 'light';
}

function paint(mode) {
    const el = document.documentElement;
    if (effective(mode) === 'dark') el.setAttribute('data-theme', 'dark');
    else el.removeAttribute('data-theme');
}

// When in 'system' mode, track OS changes live; in explicit modes, ignore them.
mq.addEventListener('change', () => { if (getSaved() === 'system') paint('system'); });

export function getSaved() {
    return localStorage.getItem(KEY) || 'system';
}

export function set(mode) {
    localStorage.setItem(KEY, mode);
    paint(mode);
}

// Re-assert the stored mode (the pre-paint script already applied it; this keeps the live media
// listener authoritative and is a no-op visually).
export function sync() {
    paint(getSaved());
}
