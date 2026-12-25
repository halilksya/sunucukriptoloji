const timeElement = document.getElementById("clock-time");
const dateElement = document.getElementById("clock-date");

function tick() {
    const now = new Date();
    timeElement.textContent = now.toLocaleTimeString("tr-TR", { hour12: false });
    dateElement.textContent = now.toLocaleDateString("tr-TR", { day: "numeric", month: "long", weekday: "long" });
    setTimeout(tick, 1000 - now.getMilliseconds());
}

tick();
