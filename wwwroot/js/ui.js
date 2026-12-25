import { certificateUrl } from "./api.js";

const notice = document.getElementById("notice");

export function showNotice(message, isError = false) {
    notice.textContent = message;
    notice.classList.toggle("is-error", isError);
    notice.hidden = false;
}

export function hideNotice() {
    notice.hidden = true;
}

export function showCertificateNotice() {
    showNotice("Güvenli adrese ulaşılamadı. ", true);

    const link = document.createElement("a");
    link.href = certificateUrl;
    link.target = "_blank";
    link.rel = "noopener";
    link.textContent = "Sertifikayı onayla";
    notice.append(link, " ve tekrar dene.");
}

export function showView(name) {
    for (const view of document.querySelectorAll("[data-view]"))
        view.hidden = view.dataset.view !== name;

    for (const tab of document.querySelectorAll("[data-tab]"))
        tab.setAttribute("aria-current", tab.dataset.tab === name ? "page" : "false");
}

// İstek sürerken düğmeyi kapatır, böylece çift tıklama iki istek göndermez.
export async function withBusy(button, action) {
    button.disabled = true;
    try {
        await action();
    } finally {
        button.disabled = false;
    }
}
