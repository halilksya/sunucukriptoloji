import * as api from "./api.js";
import * as store from "./store.js";
import { exchangeKey } from "./key-exchange.js";
import * as messages from "./messages.js";
import { hideNotice, showCertificateNotice, showNotice, showView, withBusy } from "./ui.js";

const loginForm = document.getElementById("login-form");
const registerForm = document.getElementById("register-form");
const connectionForm = document.getElementById("connection-form");
const secureFields = document.getElementById("secure-options");
const logoutButton = document.getElementById("logout");

const METHOD_LABELS = { rsa: "RSA", dh: "Diffie-Hellman", ecc: "ECC", kyber: "Kyber" };
const AES_LABELS = { library: "kütüphane AES", manual: "manuel AES" };

let session = store.loadSession();

function setTabHidden(name, hidden) {
    document.querySelector(`[data-tab="${name}"]`).hidden = hidden;
}

function describeMode({ method, cipher }) {
    return cipher ? `Güvenli, ${METHOD_LABELS[method]}, ${AES_LABELS[cipher.aes]}` : "Güvensiz";
}

function render() {
    api.setSession(session);

    setTabHidden("login", session !== null);
    setTabHidden("register", session !== null);
    setTabHidden("connection", session === null);
    setTabHidden("messages", !session?.connected);
    logoutButton.hidden = session === null;

    if (session?.connected) {
        document.getElementById("connection-mode").textContent = describeMode(session);
        messages.start(session, handleError);
        showView("messages");
    } else {
        messages.stop();
        showView(session ? "connection" : "login");
    }
}

function setSession(value) {
    session = value;
    if (session) store.saveSession(session);
    else store.clearSession();
    render();
}

function handleError(error) {
    if (!(error instanceof api.ApiError)) throw error;

    if (error.status === 401 && session) {
        setSession(null);
        showNotice("Oturum kapandı.", true);
        return;
    }

    showNotice(error.message, true);
}

function handleAuthError(error) {
    if (error.status === 0) showCertificateNotice();
    else handleError(error);
}

for (const tab of document.querySelectorAll("[data-tab]"))
    tab.addEventListener("click", () => {
        hideNotice();
        showView(tab.dataset.tab);
    });

loginForm.addEventListener("submit", event => {
    event.preventDefault();
    const { username, password } = Object.fromEntries(new FormData(loginForm));

    withBusy(event.submitter, async () => {
        try {
            const result = await api.login(username.trim(), password);
            loginForm.reset();
            hideNotice();
            setSession({ username: result.username, token: result.token, connected: false });
        } catch (error) {
            handleAuthError(error);
        }
    });
});

registerForm.addEventListener("submit", event => {
    event.preventDefault();
    const { username, password } = Object.fromEntries(new FormData(registerForm));

    withBusy(event.submitter, async () => {
        try {
            await api.register(username.trim(), password);
            registerForm.reset();
            loginForm.elements.username.value = username.trim();
            showView("login");
            showNotice("Hesap oluşturuldu.");
            loginForm.elements.password.focus();
        } catch (error) {
            handleAuthError(error);
        }
    });
});

function updateSecureFields() {
    const secure = connectionForm.elements.mode.value === "secure";
    secureFields.hidden = !secure;
    secureFields.disabled = !secure;
}

connectionForm.addEventListener("change", updateSecureFields);

connectionForm.addEventListener("submit", event => {
    event.preventDefault();

    const { mode, method, aes } = Object.fromEntries(new FormData(connectionForm));

    withBusy(event.submitter, async () => {
        await messages.stop();
        try {
            await api.connect(mode, method);
            // Sunucu eski anahtarı sildi, değişim yarıda kalırsa eski oturumla devam edilmemeli.
            setSession({ username: session.username, token: session.token, connected: false });

            const cipher = mode === "secure" ? { aes, key: await exchangeKey(method) } : undefined;
            setSession({ ...session, connected: true, method, cipher });
            showNotice("Bağlandı.");
        } catch (error) {
            render();
            handleError(error);
        }
    });
});

logoutButton.addEventListener("click", () => {
    withBusy(logoutButton, async () => {
        await messages.stop();
        try {
            await api.logout();
            store.clearMessages(session.username);
            setSession(null);
            showNotice("Çıkış yapıldı.");
        } catch (error) {
            render();
            handleError(error);
        }
    });
});

updateSecureFields();
render();
