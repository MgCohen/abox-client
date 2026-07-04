// Startup intro screen (#splash) controller — the in-app boot splash (gap 2 in
// docs/splash-and-loading.md). Plays the Morph-aperture intro (splash.css) over the
// framework boot window, then melts back to the empty screen and hands over to the real app.
//
// Handoff model — "brand moment": the splash exits only when BOTH
//   1. the intro has reached its settled state and held a beat (MELT_AT), AND
//   2. the app shell has rendered real content into #app (Blazor replaced the .boot placeholder).
// So the whole animation always plays; on a slow boot the settled logo simply holds until content
// is ready. We never wait on DATA — that's gap 3 (per-screen loading), not the splash.
//
// Exit: a staged close (splash--exit) that follows the Morph exit grammar — the cutout dot runs
// its custom close, the wordmark fades + scales out, then the board melts back to the empty --bg
// screen — after which the node is removed; the app's background is the same --bg, so the seam is
// invisible. A plain cross-fade (splash--done) is the fast escape-hatch instead, used for:
//   - a failed boot (Blazor's #blazor-error-ui becomes visible) — dismiss so the error shows;
//   - a hard timeout — force-dismiss even if content never appears (never trap the user);
//   - reduced motion — no melt, just a plain fade.
//
// Framework-agnostic: a MutationObserver on #app, no interop. Consumed by the MAUI
// (BlazorWebView) head only — the web head dropped its splash once the public welcome page
// (src/ABox.Client.Welcome) took over the brand moment before sign-in.
(function () {
    var splash = document.getElementById('splash');
    var app = document.getElementById('app');
    if (!splash || !app) {
        return;
    }

    var reduceMotion = matchMedia('(prefers-reduced-motion: reduce)').matches;

    // Keep timing in sync with splash.css: --lead-in (0.25s) + --dot-delay (3.3s) + --dot-dur
    // (0.95s) = ~4.5s for the intro to finish, then ~1s holding the settled logo → EXIT_AT 5.5s,
    // when the staged exit runs. Reduced motion skips the intro, so a tiny flash-guard applies.
    var EXIT_AT = reduceMotion ? 400 : 5500;
    // Exit choreography (after .splash--exit): cutout close + text-out, then the board melt
    // (--melt-delay 600 + --melt-dur 600 = 1200ms). MELT_END is only a SAFETY fallback — the empty
    // hold is actually triggered by the board melt's animationend (see exitStaged), so it can't
    // start early. Then the empty --bg screen holds for EMPTY_HOLD before the handover.
    var MELT_END = 1200;
    var EMPTY_HOLD = 900;     // deliberate empty-screen beat after the melt fully finishes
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

    // Normal exit: staged close (cutout close → text out → board melt), then — once the board's
    // melt has ACTUALLY finished — hold the empty --bg screen for EMPTY_HOLD before removing (app
    // shows through, same bg). Keying the empty beat off the melt's animationend (not a fixed
    // timer) guarantees the screen is fully blank before the hold starts, so the wait isn't eaten.
    function exitStaged() {
        if (dismissed) {
            return;
        }
        dismissed = true;
        teardown();
        splash.classList.add('splash--exit');

        var board = splash.querySelector('.splash__board');
        var held = false;
        function holdThenRemove() {
            if (held) {
                return;
            }
            held = true;
            setTimeout(remove, EMPTY_HOLD);   // the empty-screen beat, AFTER the melt is done
        }
        if (board) {
            // The board's only exit animation is raise-out; ignore the dot/text animationend that
            // bubble up from descendants by matching the board itself.
            board.addEventListener('animationend', function (e) {
                if (e.target === board) {
                    holdThenRemove();
                }
            });
            setTimeout(holdThenRemove, MELT_END + 250);   // safety if animationend never fires
        } else {
            setTimeout(holdThenRemove, MELT_END);
        }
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
