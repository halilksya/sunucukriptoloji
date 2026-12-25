import * as api from "./api.js";
import * as store from "./store.js";
import { showNotice, withBusy } from "./ui.js";

// Kestrel varsayılan olarak 30.000.000 byte üstündeki istekleri reddeder.
const MAX_FILE_SIZE = 29_000_000;
const POLL_INTERVAL = 2000;

const sendForm = document.getElementById("send-form");
const sendFileButton = document.getElementById("send-file");
const inboxList = document.getElementById("inbox");

let currentUser = null;
let onError = null;
let inbox = [];
let timer = null;
let offline = false;

function createItem(name, createdAt, body) {
    const item = document.createElement("li");
    item.className = "message";

    const head = document.createElement("div");
    head.className = "message-head";
    const who = document.createElement("strong");
    who.textContent = name;
    const when = document.createElement("time");
    when.dateTime = createdAt;
    when.textContent = new Date(createdAt).toLocaleTimeString("tr-TR", { hour: "2-digit", minute: "2-digit" });
    head.append(who, when);

    const content = document.createElement("div");
    content.className = "message-body";
    content.textContent = body;

    item.append(head, content);
    return item;
}

function formatSize(bytes) {
    return bytes < 1_000_000
        ? `${Math.ceil(bytes / 1000)} KB`
        : `${(bytes / 1_000_000).toLocaleString("tr-TR", { maximumFractionDigits: 1 })} MB`;
}

function renderInbox() {
    inboxList.replaceChildren(...inbox.toReversed().map(message => {
        if (message.kind === "text")
            return createItem(message.senderId, message.createdAt, message.text);

        const item = createItem(message.senderId, message.createdAt, `${message.fileName} (${formatSize(message.fileSizeInBytes)})`);
        const button = document.createElement("button");
        button.type = "button";
        button.textContent = "İndir";
        button.setAttribute("aria-label", `${message.fileName} dosyasını indir`);
        button.addEventListener("click", () => withBusy(button, () => download(message)));
        item.append(button);
        return item;
    }));

    document.getElementById("inbox-empty").hidden = inbox.length > 0;
}

async function download(message) {
    try {
        const url = URL.createObjectURL(await api.downloadFile(message.messageId));
        const link = document.createElement("a");
        link.href = url;
        link.download = message.fileName;
        link.click();
        setTimeout(() => URL.revokeObjectURL(url), 10_000);

        message.received = true;
        store.saveMessages("inbox", currentUser, inbox);
        await acknowledgeReceived();
    } catch (error) {
        onError(error);
    }
}

// Metin görününce, PDF ise indirilince onaylanır. Gönderilemeyen onay sonraki turda yeniden denenir.
async function acknowledgeReceived() {
    const user = currentUser;

    for (const message of inbox.filter(item => item.received && !item.acknowledged)) {
        await api.acknowledge(message.messageId);
        if (currentUser !== user) return;
        message.acknowledged = true;
        store.saveMessages("inbox", user, inbox);
    }
}

async function poll() {
    const user = currentUser;

    try {
        const received = await api.fetchInbox();
        if (currentUser !== user) return;

        if (received.length > 0) {
            inbox.push(...received.map(message => ({ ...message, received: message.kind === "text" })));
            store.saveMessages("inbox", user, inbox);
            renderInbox();
        }

        await acknowledgeReceived();

        if (offline) {
            offline = false;
            showNotice("Bağlantı geri geldi.");
        }
    } catch (error) {
        if (currentUser !== user) return;

        // Bağlantı kopukken aynı uyarı her turda tekrarlanmaz.
        if (error.status !== 0 || !offline) onError(error);
        offline = error.status === 0;
    }

    if (currentUser === user) timer = setTimeout(poll, POLL_INTERVAL);
}

export function start(username, errorHandler) {
    stop();
    currentUser = username;
    onError = errorHandler;
    inbox = store.loadMessages("inbox", username);
    renderInbox();
    poll();
}

export function stop() {
    currentUser = null;
    clearTimeout(timer);
    offline = false;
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
