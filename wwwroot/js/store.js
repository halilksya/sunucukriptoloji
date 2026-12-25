// sessionStorage sekmeye özeldir: yenilemede silinmez, iki sekmede iki ayrı hesap açılabilir.
const SESSION_KEY = "papirus.session";

function read(key, fallback) {
    return JSON.parse(sessionStorage.getItem(key)) ?? fallback;
}

export function loadSession() {
    return read(SESSION_KEY, null);
}

export function saveSession(session) {
    sessionStorage.setItem(SESSION_KEY, JSON.stringify(session));
}

export function clearSession() {
    sessionStorage.removeItem(SESSION_KEY);
}
