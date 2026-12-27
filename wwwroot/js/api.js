import { encryptText } from "./crypto.js";
import { nextTokenCounter } from "./store.js";

// Kayıt ve giriş sadece HTTPS (5051) üzerinden kabul edilir, diğer istekler sayfanın kendi adresine gider.
const secureOrigin = location.protocol === "https:" ? location.origin : `https://${location.hostname}:5051`;

export const certificateUrl = `${secureOrigin}/certificate.html`;

export class ApiError extends Error {
    constructor(message, status) {
        super(message);
        this.status = status;
    }
}

let session = null;
let queue = Promise.resolve();

export function setSession(value) {
    session = value;
}

// Sunucu, anahtar değişiminden sonra token'ı sadece şifreli ve artan bir sayaçla kabul eder.
function createAuthorization() {
    const { username, token, cipher } = session;
    if (!cipher) return `Bearer ${token}`;

    return `Encrypted ${encodeURIComponent(username)}:${encryptText(cipher, `${token}:${nextTokenCounter()}`)}`;
}

async function readError(response) {
    const body = await response.text();

    if (response.headers.get("Content-Type")?.includes("json")) {
        const { title } = JSON.parse(body);
        return title;
    }

    return body;
}

async function request(path, { method = "GET", json, form, origin = "" } = {}) {
    const headers = {};
    if (session) headers.Authorization = createAuthorization();
    if (json) headers["Content-Type"] = "application/json";

    let response;
    try {
        response = await fetch(origin + path, { method, headers, body: json ? JSON.stringify(json) : form });
    } catch {
        // Tarayıcı, kapalı sunucu ile onaylanmamış sertifikayı ayırt ettirmez.
        throw new ApiError("Sunucuya ulaşılamadı.", 0);
    }

    if (!response.ok)
        throw new ApiError(await readError(response) || `İstek başarısız oldu (${response.status}).`, response.status);

    return response;
}

// Sayaçlar sunucuya sırayla varsın diye her istek bir öncekinin bitmesini bekler.
function send(path, options) {
    const response = queue.then(() => request(path, options));
    queue = response.catch(() => {});
    return response;
}

export async function register(username, password) {
    await send("/api/auth/register", { method: "POST", json: { username, password }, origin: secureOrigin });
}

export async function login(username, password) {
    const response = await send("/api/auth/login", { method: "POST", json: { username, password }, origin: secureOrigin });
    return response.json();
}

export async function logout() {
    await send("/api/auth/logout", { method: "POST" });
}

export async function connect(mode, method) {
    await send("/api/session/connect", { method: "POST", json: { mode, method } });
}

export async function initKeyExchange() {
    const response = await send("/api/key-exchange/init", { method: "POST" });
    return response.json();
}

export async function completeKeyExchange(clientPayload) {
    await send("/api/key-exchange/complete", { method: "POST", json: { clientPayload } });
}

export async function sendText(recipientId, content) {
    const response = await send("/api/messages/text", { method: "POST", json: { recipientId, ...content } });
    return response.json();
}

export async function sendFile(recipientId, file, fileName) {
    const form = new FormData();
    form.append("recipientId", recipientId);
    form.append("file", file, fileName);

    const response = await send("/api/messages/file", { method: "POST", form });
    return response.json();
}

export async function fetchInbox() {
    const response = await send("/api/messages/inbox");
    return response.json();
}

export async function downloadFile(messageId) {
    const response = await send(`/api/messages/${messageId}/file`);
    return response.blob();
}

export async function acknowledge(messageId) {
    await send(`/api/messages/${messageId}/ack`, { method: "POST" });
}

export async function fetchStatus(messageId) {
    const response = await send(`/api/messages/${messageId}`);
    return (await response.json()).status;
}
