// Small progressive enhancements for the statically rendered (SSR) pages. Everything still works without JS.
(function () {
    const reducedMotion = window.matchMedia("(prefers-reduced-motion: reduce)");

    // Show/hide toggle for password fields.
    window.lifepointToggleSecret = function (button) {
        const input = document.getElementById(button.getAttribute("aria-controls"));
        if (!input) return;
        const reveal = input.type === "password";
        input.type = reveal ? "text" : "password";
        button.setAttribute("aria-pressed", String(reveal));
        button.setAttribute("aria-label", reveal ? "Hide password" : "Show password");
    };

    // In-page navigation without "#section" in the address bar: <button data-scroll-to="section-id">.
    document.addEventListener("click", function (event) {
        const trigger = event.target.closest("[data-scroll-to]");
        if (!trigger) return;
        const section = document.getElementById(trigger.getAttribute("data-scroll-to"));
        if (!section) return;
        section.scrollIntoView({ behavior: reducedMotion.matches ? "auto" : "smooth", block: "start" });
        // Move keyboard/screen-reader focus to the section too, without a second jump.
        section.setAttribute("tabindex", "-1");
        section.focus({ preventScroll: true });
    });

    // Scroll reveal: elements marked data-reveal fade and rise in the first time they enter the viewport.
    // The hidden starting state only applies once <html> has the lp-reveal class, so content is never
    // hidden when JS is off, IntersectionObserver is missing, or the user prefers reduced motion.
    let observer = null;

    function setUpReveal() {
        if (reducedMotion.matches || !("IntersectionObserver" in window)) return;
        document.documentElement.classList.add("lp-reveal");
        observer ??= new IntersectionObserver(function (entries) {
            for (const entry of entries) {
                if (!entry.isIntersecting) continue;
                entry.target.classList.add("is-revealed");
                observer.unobserve(entry.target);
            }
        }, { rootMargin: "0px 0px -8% 0px", threshold: 0.12 });
        document.querySelectorAll("[data-reveal]:not(.is-revealed)").forEach(function (el) { observer.observe(el); });
    }

    // Blazor enhanced navigation patches the DOM in place. When two pages share markup (login and
    // forgot-password both render .auth-card), the element is reused and its entrance animation would not
    // replay, so restart entrance animations whenever the path changes. Form posts keep the same path.
    let lastPath = location.pathname;

    function onEnhancedLoad() {
        if (location.pathname !== lastPath) {
            lastPath = location.pathname;
            if (!reducedMotion.matches) {
                document.getAnimations().forEach(function (animation) {
                    if (animation.animationName === "lp-rise") {
                        animation.cancel();
                        animation.play();
                    }
                });
            }
        }
        setUpReveal();
    }

    document.addEventListener("DOMContentLoaded", function () {
        setUpReveal();
        window.Blazor?.addEventListener("enhancedload", onEnhancedLoad);
    });
})();
