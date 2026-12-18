document.querySelectorAll("[data-password-toggle]").forEach(button => {
    const input = document.getElementById(button.getAttribute("aria-controls"));
    if (!(input instanceof HTMLInputElement)) {
        return;
    }

    button.hidden = false;
    button.addEventListener("click", () => {
        const show = input.type === "password";
        input.type = show ? "text" : "password";
        button.textContent = show ? "Gizle" : "Göster";
        button.setAttribute("aria-label", show ? "Parolayı gizle" : "Parolayı göster");
    });
});

const serverError = document.querySelector(".identity-errors.validation-summary-errors, .identity-form .input-validation-error");
serverError?.focus();
