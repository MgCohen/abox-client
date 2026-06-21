// Startup intro screen (#splash) controller — the in-app boot splash (gap 2 in
// docs/splash-and-loading.md). Plays the Morph-aperture intro (splash.css) over the
// framework boot window, then melts back to the empty screen and hands over to the real app.
//
// Handoff model — "brand moment": the splash exits only when BOTH
//   1. the intro has reached its settled state and held a beat (MELT_AT), AND
//   2. the app shell has rendered real content into #app (Blazor replaced the .boot placeholder).
// So the whole animation always plays; on a slow boot the idle "breathe" loop covers the wait.
// We never wait on DATA — that's gap 3 (per-screen loading), not the splash.
//
// Exit: a staged close (splash--exit) that follows the Morph exit grammar — the cutout dot runs
// its custom close, the wordmark fades + scales out, then the board melts back to the empty --bg
// screen — after which the node is removed; the app's background is the same --bg, so the seam is
// invisible. A plain cross-fade (splash--done) is the fast escape-hatch instead, used for:
//   - a failed boot (Blazor's #blazor-error-ui becomes visible) — dismiss so the error shows;
//   - a hard timeout — force-dismiss even if content never appears (never trap the user);
//   - reduced motion — no melt, just a plain fade.
//
// Framework-agnostic: a MutationObserver on #app, no interop — same path for the WASM (web)
// and BlazorWebView (MAUI) heads.
(function () {
    var splash = document.getElementById('splash');
    var app = document.getElementById('app');
    if (!splash || !app) {
        return;
    }

    var reduceMotion = matchMedia('(prefers-reduced-motion: reduce)').matches;

    // Keep timing in sync with splash.css: a --lead-in (0.25s) empty beat, then the cutout dot
    // finishes opening at --dot-delay (3.3s) + --dot-dur (0.95s) → ~4.5s; hold ~1s on the settled
    // logo, then run the staged exit. Reduced motion skips the intro, so a tiny flash-guard applies.
    var EXIT_AT = reduceMotion ? 400 : 5500;
    // Exit choreography (after .splash--exit): cutout close + text-out, then the board melt ends at
    // --melt-delay (600) + --melt-dur (600) = 1200ms; then hold a deliberate beat on the empty
    // --bg screen for EMPTY_HOLD before removing the node and handing over. Keep in sync with splash.css.
    var MELT_END = 1200;
    var EMPTY_HOLD = 500;     // deliberate empty-screen beat after the melt, before handover
    var EXIT_MS = MELT_END + EMPTY_HOLD;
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

    function teardown() {
        clearTimeout(hardTimer);
        appObserver.disconnect();
        errorObserver.disconnect();
    }

    function remove() {
        if (splash.parentNode) {
            splash.parentNode.removeChild(splash);
        }
    }

    // Normal exit: staged close (cutout close → text out → board melt), then remove (app shows
    // through, same bg).
    function exitStaged() {
        if (dismissed) {
            return;
        }
        dismissed = true;
        teardown();
        splash.classList.add('splash--exit');
        setTimeout(remove, EXIT_MS);
    }

    // Fast escape-hatch exit: a plain cross-fade (failed boot / hard timeout / reduced motion).
    function fadeOut() {
        if (dismissed) {
            return;
        }
        dismissed = true;
        teardown();
        splash.classList.add('splash--done');
        splash.addEventListener('transitionend', remove, { once: true });
        setTimeout(remove, FADE_MS);
    }

    var exit = reduceMotion ? fadeOut : exitStaged;

    // Once the shell has content, hold until the settle beat (EXIT_AT), then run the exit.
    function maybeDismiss() {
        if (scheduled || dismissed || !appHasRealContent()) {
            return;
        }
        scheduled = true;
        appObserver.disconnect();
        setTimeout(exit, Math.max(0, EXIT_AT - (now() - shownAt)));
    }

    var appObserver = new MutationObserver(maybeDismiss);
    appObserver.observe(app, { childList: true });

    // Escape hatch: surface a failed boot. #blazor-error-ui is display:none until Blazor reveals it.
    var errorUi = document.getElementById('blazor-error-ui');
    var errorObserver = new MutationObserver(function () {
        if (errorUi && getComputedStyle(errorUi).display !== 'none') {
            fadeOut();
        }
    });
    if (errorUi) {
        errorObserver.observe(errorUi, { attributes: true, attributeFilter: ['style', 'class'] });
    }

    var hardTimer = setTimeout(fadeOut, HARD_TIMEOUT);

    // The shell may already be mounted by the time this defer-script runs (warm boot).
    maybeDismiss();
})();
