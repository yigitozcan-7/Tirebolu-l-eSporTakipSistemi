// Sayfa yüklenmeden önce kayıtlı temayı uygula
(function () {
    const savedTheme = localStorage.getItem("selectedTheme") || "light";
    if (savedTheme !== "light") {
        document.documentElement.setAttribute("data-theme", savedTheme);
    }
})();

document.addEventListener("DOMContentLoaded", () => {
    const currentTheme = localStorage.getItem("selectedTheme") || "light";
    updateActiveButton(currentTheme);
});

function setTheme(themeName) {
    if (themeName === "light") {
        document.documentElement.removeAttribute("data-theme");
    } else {
        document.documentElement.setAttribute("data-theme", themeName);
    }
    localStorage.setItem("selectedTheme", themeName);
    updateActiveButton(themeName);
}

function updateActiveButton(themeName) {
    document.querySelectorAll(".theme-btn").forEach(btn => {
        btn.classList.remove("active-theme");
        if (btn.dataset.themeBtn === themeName) {
            btn.classList.add("active-theme");
        }
    });
}