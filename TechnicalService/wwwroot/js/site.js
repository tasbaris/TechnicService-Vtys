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


const statusForm = document.querySelector("[data-service-status-form]");
if (statusForm) {
    const status = statusForm.querySelector("[data-service-status]");
    const note = statusForm.querySelector("[data-service-status-note]");
    const submit = statusForm.querySelector("[data-service-status-submit]");
    const isCancellation = () => status.value === statusForm.dataset.cancelStatus;

    const updateStatusAction = () => {
        const cancelling = isCancellation();
        note.required = cancelling;
        submit.classList.toggle("btn-primary", !cancelling);
        submit.classList.toggle("btn-outline-danger", cancelling);
        submit.textContent = cancelling ? "İptali onayla" : "Durum değişikliğini onayla";
    };

    status.addEventListener("change", updateStatusAction);
    updateStatusAction();

    statusForm.addEventListener("submit", event => {
        if (!statusForm.checkValidity()) {
            event.preventDefault();
            statusForm.reportValidity();
            return;
        }

        if (isCancellation() && !note.value.trim()) {
            event.preventDefault();
            note.setCustomValidity("İptal gerekçesi girin.");
            note.reportValidity();
            return;
        }

        const message = isCancellation()
            ? "Bu servis kaydını iptal etmek istediğinizden emin misiniz?"
            : "Servis durumunu " + status.selectedOptions[0].textContent.trim() + " olarak değiştirmek istiyor musunuz?";

        if (!window.confirm(message)) {
            event.preventDefault();
        }
    });

    note.addEventListener("input", () => note.setCustomValidity(""));
    status.addEventListener("change", () => note.setCustomValidity(""));
}


const partUseForm = document.querySelector("[data-part-use-form]");
if (partUseForm) {
    const submit = partUseForm.querySelector("[data-part-use-submit]");
    const originalLabel = submit.textContent;

    partUseForm.addEventListener("submit", event => {
        if (submit.disabled) {
            event.preventDefault();
            return;
        }

        if (event.defaultPrevented || !partUseForm.checkValidity()
            || (window.jQuery?.fn.valid && !window.jQuery(partUseForm).valid())) {
            event.preventDefault();
            partUseForm.reportValidity();
            return;
        }

        submit.disabled = true;
        submit.textContent = "Kaydediliyor…";
        partUseForm.setAttribute("aria-busy", "true");
    });

    window.addEventListener("pageshow", () => {
        submit.disabled = false;
        submit.textContent = originalLabel;
        partUseForm.removeAttribute("aria-busy");
    });
}


document.querySelectorAll("form[data-confirm-action]").forEach(form => {
    const button = form.querySelector("button[type='submit']");
    const label = button.textContent;

    form.addEventListener("submit", event => {
        if (button.disabled || !window.confirm(form.dataset.confirmAction)) {
            event.preventDefault();
            return;
        }

        button.disabled = true;
        button.textContent = "Kaydediliyor…";
        form.setAttribute("aria-busy", "true");
    });

    window.addEventListener("pageshow", () => {
        button.disabled = false;
        button.textContent = label;
        form.removeAttribute("aria-busy");
    });
});
