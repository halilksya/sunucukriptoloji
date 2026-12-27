// sessionStorage sekmeye özeldir: yenilemede silinmez, iki sekmede iki ayrı hesap açılabilir.
const SESSION_KEY = "papirus.session";
const COUNTER_KEY = "papirus.counter";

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

// Sayfa yenilense de artmaya devam eder, sunucu eski sayaçlı isteği reddeder.
export function nextTokenCounter() {
    const counter = read(COUNTER_KEY, 0) + 1;
    sessionStorage.setItem(COUNTER_KEY, counter);
    return counter;
}

// Sunucu her mesajı bir kez verir, bu yüzden gelenler burada saklanır.
function messagesKey(box, username) {
    return `papirus.${box}.${username}`;
}

export function loadMessages(box, username) {
    return read(messagesKey(box, username), []);
}

export function saveMessages(box, username, messages) {
    sessionStorage.setItem(messagesKey(box, username), JSON.stringify(messages));
}

export function clearMessages(username) {
    for (const box of ["inbox", "outbox"])
        sessionStorage.removeItem(messagesKey(box, username));
}
