import * as api from "./api.js";
import { decryptFile, decryptText, encryptFile, encryptText } from "./crypto.js";
import * as store from "./store.js";
import { showNotice, withBusy } from "./ui.js";

// Kestrel varsayılan olarak 30.000.000 byte üstündeki istekleri reddeder.
const MAX_FILE_SIZE = 29_000_000;
const POLL_INTERVAL = 2000;
const STATUS_LABELS = {
    pending: "Bekliyor",
    delivered: "Teslim edildi",
    acknowledged: "Onaylandı"
};

const sendForm = document.getElementById("send-form");
const sendFileButton = document.getElementById("send-file");
const inboxList = document.getElementById("inbox");
const outboxList = document.getElementById("outbox");

let currentUser = null;
let aesKey = null;
let onError = null;
let inbox = [];
let outbox = [];
let timer = null;
let running = Promise.resolve();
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
        // Sunucu dosyayı mesajın geldiği andaki değil, şu anki moda göre gönderir.
        const content = await api.downloadFile(message.messageId);
        const url = URL.createObjectURL(aesKey ? await decryptFile(aesKey, content) : content);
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

function renderOutbox() {
    outboxList.replaceChildren(...outbox.toReversed().map(message => {
        const item = createItem(message.recipientId, message.createdAt, message.body);
        const status = document.createElement("div");
        status.className = `message-status is-${message.status}`;
        status.textContent = STATUS_LABELS[message.status];
        item.append(status);
        return item;
    }));

    document.getElementById("outbox-empty").hidden = outbox.length > 0;
}

function addToOutbox(user, message, body) {
    outbox.push({
        messageId: message.messageId,
        recipientId: message.recipientId,
        createdAt: message.createdAt,
        status: message.status,
        body
    });
    store.saveMessages("outbox", user, outbox);
    renderOutbox();
}

async function refreshStatuses() {
    const user = currentUser;

    for (const message of outbox.filter(item => item.status !== "acknowledged")) {
        const status = await api.fetchStatus(message.messageId);
        if (currentUser !== user) return;
        if (status === message.status) continue;

        message.status = status;
        store.saveMessages("outbox", user, outbox);
        renderOutbox();
    }
}

function readMessage({ cipherText, ...message }) {
    const text = cipherText ? decryptText(aesKey, cipherText) : message.text;
    return { ...message, text, received: message.kind === "text" };
}

async function poll() {
    const user = currentUser;

    try {
        const received = await api.fetchInbox();

        // Sunucu bu mesajları bir daha vermez, bu yüzden arada durdurulmuş olsa bile önce saklanır.
        if (received.length > 0) {
            inbox.push(...received.map(readMessage));
            store.saveMessages("inbox", user, inbox);
            renderInbox();
        }

        if (currentUser !== user) return;

        await acknowledgeReceived();
        await refreshStatuses();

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

    if (currentUser === user) timer = setTimeout(runPoll, POLL_INTERVAL);
}

function runPoll() {
    running = poll();
}

export function start(session, errorHandler) {
    stop();
    currentUser = session.username;
    aesKey = session.aesKey ?? null;
    onError = errorHandler;
    inbox = store.loadMessages("inbox", currentUser);
    renderInbox();
    outbox = store.loadMessages("outbox", currentUser);
    renderOutbox();
    runPoll();
}

// Süren sorgu bitince çözülen bir Promise döner.
export function stop() {
    currentUser = null;
    clearTimeout(timer);
    offline = false;
    return running;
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
        const user = currentUser;
        try {
            const content = aesKey ? { cipherText: encryptText(aesKey, text) } : { text };
            addToOutbox(user, await api.sendText(recipient, content), text);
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
        const user = currentUser;
        try {
            const content = aesKey ? await encryptFile(aesKey, file) : file;
            addToOutbox(user, await api.sendFile(recipient, content, file.name), file.name);
            sendForm.elements.file.value = "";
            showNotice("PDF gönderildi.");
        } catch (error) {
            onError(error);
        }
    });
});
