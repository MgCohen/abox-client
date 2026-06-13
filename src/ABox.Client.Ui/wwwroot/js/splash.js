// Dismisses the startup intro screen (#splash) once Blazor has mounted real content
// into #app. Framework-agnostic: it just watches the #app subtree, so it works the
// same for the WASM (web) and BlazorWebView (MAUI) heads with no interop or wiring
// into the render pipeline. Keeps the splash up for a short minimum so a warm/cached
// boot doesn't flash it for a single frame.
(function () {
    var splash = document.getElementById('splash');
    var app = document.getElementById('app');
    if (!splash || !app) {
        return;
    }

    var MIN_VISIBLE_MS = 650;
    var shownAt = (window.performance && performance.now) ? performance.now() : Date.now();
    var dismissed = false;

    function now() {
        return (window.performance && performance.now) ? performance.now() : Date.now();
    }

    // Ready === the static ".boot" placeholder has been replaced by app content.
    function appReady() {
        if (app.querySelector('.boot')) {
            return app.children.length > 1;
        }
        return app.children.length > 0;
    }

    function remove() {
        if (splash && splash.parentNode) {
            splash.parentNode.removeChild(splash);
        }
    }

    function dismiss() {
        if (dismissed) {
            return;
        }
        dismissed = true;

        var wait = Math.max(0, MIN_VISIBLE_MS - (now() - shownAt));
        setTimeout(function () {
            splash.classList.add('splash--done');
            splash.addEventListener('transitionend', remove, { once: true });
            // Fallback in case the transition never fires (e.g. reduced motion).
            setTimeout(remove, 800);
        }, wait);
    }

    var observer = new MutationObserver(function () {
        if (appReady()) {
            observer.disconnect();
            dismiss();
        }
    });
    observer.observe(app, { childList: true, subtree: true });

    // Guard against the app having already rendered before this script ran.
    if (appReady()) {
        observer.disconnect();
        dismiss();
    }
})();
