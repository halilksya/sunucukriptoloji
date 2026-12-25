import * as api from "./api.js";
import { showNotice, withBusy } from "./ui.js";

// Kestrel varsayılan olarak 30.000.000 byte üstündeki istekleri reddeder.
const MAX_FILE_SIZE = 29_000_000;

const sendForm = document.getElementById("send-form");
const sendFileButton = document.getElementById("send-file");

let currentUser = null;
let onError = null;

export function start(username, errorHandler) {
    stop();
    currentUser = username;
    onError = errorHandler;
}

export function stop() {
    currentUser = null;
}

function readRecipient() {
    const input = sendForm.elements.recipient;
    input.value = input.value.trim();
    return input.reportValidity() ? input.value : null;
}

sendForm.addEventListener("submit", event => {
    event.preventDefault();
    const recipient = readRecipient();
    const text = sendForm.elements.text.value;
    if (!recipient) return;

    if (!text.trim()) {
        showNotice("Mesaj boş.", true);
        sendForm.elements.text.focus();
        return;
    }

    withBusy(sendForm.querySelector("[type=submit]"), async () => {
        try {
            await api.sendText(recipient, text);
            sendForm.elements.text.value = "";
            showNotice("Mesaj gönderildi.");
        } catch (error) {
            onError(error);
        }
    });
});

sendFileButton.addEventListener("click", () => {
    const recipient = readRecipient();
    const file = sendForm.elements.file.files[0];
    if (!recipient) return;

    if (!file) {
        showNotice("PDF seçilmedi.", true);
        return;
    }

    if (file.size > MAX_FILE_SIZE) {
        showNotice("PDF en fazla 29 MB olabilir.", true);
        return;
    }

    withBusy(sendFileButton, async () => {
        try {
            await api.sendFile(recipient, file);
            sendForm.elements.file.value = "";
            showNotice("PDF gönderildi.");
        } catch (error) {
            onError(error);
        }
    });
});
