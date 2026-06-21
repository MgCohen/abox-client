// Startup intro screen (#splash) controller — the in-app boot splash (gap 2 in
// docs/splash-and-loading.md). Plays the Morph-aperture intro (splash.css) over the
// framework boot window, then cross-fades to the real app.
//
// Handoff model — "brand moment": the splash dismisses only when BOTH
//   1. the intro has reached its settled state (MIN_VISIBLE — the dot finishes opening), AND
//   2. the app shell has rendered real content into #app (Blazor replaced the .boot placeholder).
// So the whole animation always plays; on a slow boot the idle "breathe" loop covers the wait,
// then we fade. We never wait on DATA — that's gap 3 (per-screen loading), not the splash.
//
// Escape hatches (a full-screen overlay must never trap the user on a failed boot):
//   - if Blazor's #blazor-error-ui becomes visible, dismiss immediately so the error shows;
//   - a hard timeout force-dismisses even if content never appears.
//
// Framework-agnostic: a MutationObserver on #app, no interop — same path for the WASM (web)
// and BlazorWebView (MAUI) heads. Reduced motion: the intro is skipped in CSS, so we also drop
// the long minimum and hand off as soon as content is ready.
(function () {
    var splash = document.getElementById('splash');
    var app = document.getElementById('app');
    if (!splash || !app) {
        return;
    }

    var reduceMotion = matchMedia('(prefers-reduced-motion: reduce)').matches;

    // Keep MIN_VISIBLE in sync with splash.css: the cutout dot finishes opening at --dot-delay
    // (3.3s) + --dot-dur (0.95s) ≈ 4.25s; hold a short beat past that so the settled logo lands
    // before the cross-fade instead of dismissing on the dot's last frame. Reduced motion shows
    // the settled board with no animation, so only a tiny flash-guard applies.
    var MIN_VISIBLE = reduceMotion ? 400 : 4900;
    var FADE_MS = 700;        // > the 520ms opacity transition in splash.css (.splash--done)
    var HARD_TIMEOUT = 15000; // absolute cap — a boot this slow has failed; don't trap the user

    var dismissed = false;
    var scheduled = false;

    function now() {
        return (window.performance && performance.now) ? performance.now() : Date.now();
    }

    var shownAt = now();

    // The shell mounted when #app holds something other than the .boot placeholder.
    function appHasRealContent() {
        for (var i = 0; i < app.children.length; i++) {
            var c = app.children[i];
            if (!c.classList || !c.classList.contains('boot')) {
                return true;
            }
        }
        return false;
    }

    function remove() {
        if (splash.parentNode) {
            splash.parentNode.removeChild(splash);
        }
    }

    function dismiss() {
        if (dismissed) {
            return;
        }
        dismissed = true;
        clearTimeout(hardTimer);
        appObserver.disconnect();
        errorObserver.disconnect();
        splash.classList.add('splash--done');                 // cross-fade out (splash.css)
        splash.addEventListener('transitionend', remove, { once: true });
        setTimeout(remove, FADE_MS);                           // fallback if no transitionend fires
    }

    // Once the shell has content, hold for the rest of MIN_VISIBLE, then fade.
    function maybeDismiss() {
        if (scheduled || dismissed || !appHasRealContent()) {
            return;
        }
        scheduled = true;
        appObserver.disconnect();
        setTimeout(dismiss, Math.max(0, MIN_VISIBLE - (now() - shownAt)));
    }

    var appObserver = new MutationObserver(maybeDismiss);
    appObserver.observe(app, { childList: true });

    // Escape hatch: surface a failed boot. #blazor-error-ui is display:none until Blazor reveals it.
    var errorUi = document.getElementById('blazor-error-ui');
    var errorObserver = new MutationObserver(function () {
        if (errorUi && getComputedStyle(errorUi).display !== 'none') {
            dismiss();
        }
    });
    if (errorUi) {
        errorObserver.observe(errorUi, { attributes: true, attributeFilter: ['style', 'class'] });
    }

    var hardTimer = setTimeout(dismiss, HARD_TIMEOUT);

    // The shell may already be mounted by the time this defer-script runs (warm boot).
    maybeDismiss();
})();
