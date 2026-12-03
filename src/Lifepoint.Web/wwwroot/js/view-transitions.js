// Loaded in <head>, before the page first renders, because "pagereveal" fires before scripts at the end of
// <body> run.
//
// Cross-page fades (@view-transition in app.css) are an enhancement. When the browser cancels one, for example
// because the sign-in form post ends in a redirect, its promises reject. Handling them here keeps Chrome from
// logging "Uncaught (in promise) InvalidStateError: Transition was aborted".
(function () {
    function quietlySkip(event) {
        const transition = event.viewTransition;
        if (!transition) return;
        for (const promise of [transition.ready, transition.finished, transition.updateCallbackDone]) promise?.catch(() => { });
    }
    window.addEventListener("pageswap", quietlySkip);
    window.addEventListener("pagereveal", quietlySkip);
})();
