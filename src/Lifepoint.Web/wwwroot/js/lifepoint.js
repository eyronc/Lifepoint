// Show/hide toggle for password fields. Plain JS so it works on statically rendered (SSR) forms.
window.lifepointToggleSecret = function (button) {
    const input = document.getElementById(button.getAttribute("aria-controls"));
    if (!input) return;
    const reveal = input.type === "password";
    input.type = reveal ? "text" : "password";
    button.setAttribute("aria-pressed", String(reveal));
    button.setAttribute("aria-label", reveal ? "Hide password" : "Show password");
};
