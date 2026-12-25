import * as api from "./api.js";
import * as store from "./store.js";
import * as messages from "./messages.js";
import { hideNotice, showCertificateNotice, showNotice, showView, withBusy } from "./ui.js";

const loginForm = document.getElementById("login-form");
const registerForm = document.getElementById("register-form");
const connectionForm = document.getElementById("connection-form");
const logoutButton = document.getElementById("logout");

let session = store.loadSession();

function setTabHidden(name, hidden) {
    document.querySelector(`[data-tab="${name}"]`).hidden = hidden;
}

function render() {
    api.setToken(session?.token ?? null);

    setTabHidden("login", session !== null);
    setTabHidden("register", session !== null);
    setTabHidden("connection", session === null);
    setTabHidden("messages", !session?.connected);
    logoutButton.hidden = session === null;

    if (session?.connected) {
        messages.start(session.username, handleError);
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

connectionForm.addEventListener("submit", event => {
    event.preventDefault();

    withBusy(event.submitter, async () => {
        await messages.stop();
        try {
            await api.connect(new FormData(connectionForm).get("mode"));
            setSession({ ...session, connected: true });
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

render();
