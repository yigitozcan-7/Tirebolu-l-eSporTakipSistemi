const LOCATIONS = [
    {
        id: "spor-salonu",
        name: "Tirebolu İlçe Spor Salonu",
        category: "Spor Tesisi",
        status: "Açık",
        lat: 41.006168,
        lon: 38.845746,
        hours: "Açılış 08:00 · Kapanış 23:00",
        phone: "0(454) 752 00 21",
        address: "Tirebolu, Giresun"
    },
    {
        id: "sukru-okan",
        name: "Amiral Şükrü Okan Cd. Rafting Alanı",
        category: "Rafting Yeri",
        status: "Süresiz olarak kapalı",
        lat: 41.00522,
        lon: 38.82760,
        hours: "Süresiz olarak kapalı",
        phone: "İletişim bilgisi eklenecek",
        address: "Amiral Şükrü Okan Cd., 28500 Tirebolu/Giresun, Türkiye"
    },
    {
        id: "acik-stadyum",
        name: "Tirebolu İlçe Açık Stadyumu",
        category: "Stadyum",
        status: "7/24 açık",
        lat: 41.009491530975836,
        lon: 38.8540226107433,
        hours: "7/24 açık",
        phone: "İletişim bilgisi eklenecek",
        address: "Akmaz Sk., 28500 Tirebolu/Giresun, Türkiye"
    }
];

let activeLocationId = LOCATIONS[0].id;
let weatherSummary = "Yükleniyor...";
let map;
let markersGroup;
let markersById = {};
let searchMarker = null;
let activeLayer = "street";
let streetLayer, satelliteLayer;
let tileErrorCount = 0;

function getActiveLocation() {
    return LOCATIONS.find((loc) => loc.id === activeLocationId) || LOCATIONS[0];
}

function getLocationColor(loc) {
    const statusText = (loc.status || "").toLowerCase();
    if (statusText.includes("kapalı")) return "#dc2626";
    if (statusText.includes("7/24")) return "#16a34a";
    return "#2563eb";
}

function initMap() {
    const first = getActiveLocation();

    map = L.map("map", { zoomControl: true }).setView([first.lat, first.lon], 15);

    streetLayer = L.tileLayer(
        "https://server.arcgisonline.com/ArcGIS/rest/services/World_Street_Map/MapServer/tile/{z}/{y}/{x}",
        { attribution: "Tiles &copy; Esri", maxZoom: 19 }
    );

    satelliteLayer = L.tileLayer(
        "https://server.arcgisonline.com/ArcGIS/rest/services/World_Imagery/MapServer/tile/{z}/{y}/{x}",
        { attribution: "Tiles &copy; Esri", maxZoom: 19 }
    );

    streetLayer.on("tileerror", () => {
        tileErrorCount += 1;
        if (activeLayer === "street" && tileErrorCount >= 4) {
            map.removeLayer(streetLayer);
            satelliteLayer.addTo(map);
            activeLayer = "satellite";
            renderPanel();
        }
    });

    streetLayer.addTo(map);
    markersGroup = L.layerGroup().addTo(map);

    LOCATIONS.forEach((loc, index) => {
        const color = getLocationColor(loc);

        const marker = L.circleMarker([loc.lat, loc.lon], {
            radius: 10,
            color: "#ffffff",
            weight: 2.5,
            fillColor: color,
            fillOpacity: 0.95
        }).bindPopup(
            `<strong>${index + 1}. ${loc.name}</strong><br>${loc.category} · <span style="color:${color};font-weight:700;">${loc.status}</span><br>${loc.address}<br>Tel: ${loc.phone}`
        );

        marker.on("click", () => selectLocation(loc.id));
        marker.addTo(markersGroup);
        markersById[loc.id] = marker;
    });

    const bounds = L.latLngBounds(LOCATIONS.map((loc) => [loc.lat, loc.lon]));
    map.fitBounds(bounds, { padding: [50, 50], maxZoom: 16 });
}

function selectLocation(id) {
    activeLocationId = id;
    const loc = getActiveLocation();

    if (map) {
        map.flyTo([loc.lat, loc.lon], 16, { duration: 0.6 });
        const marker = markersById[loc.id];
        if (marker) marker.openPopup();
    }

    weatherSummary = "Yükleniyor...";
    renderPanel();
    fetchWeather();
}

async function fetchWeather() {
    const loc = getActiveLocation();
    const url = `https://api.open-meteo.com/v1/forecast?latitude=${loc.lat}&longitude=${loc.lon}&current=temperature_2m,wind_speed_10m&timezone=auto`;

    try {
        const res = await fetch(url);
        if (!res.ok) {
            weatherSummary = "Hava durumu alınamadı";
            renderPanel();
            return;
        }
        const data = await res.json();
        const cur = data?.current;
        if (cur && typeof cur.temperature_2m === "number") {
            weatherSummary = `${Math.round(cur.temperature_2m)}°C · Rüzgâr ${Math.round(cur.wind_speed_10m ?? 0)} km/s`;
        } else {
            weatherSummary = "Hava durumu verisi yok";
        }
    } catch {
        weatherSummary = "Servis bağlantısı yok";
    }

    renderPanel();
}

function toggleLayer() {
    if (!map) return;
    if (activeLayer === "street") {
        map.removeLayer(streetLayer);
        satelliteLayer.addTo(map);
        activeLayer = "satellite";
    } else {
        tileErrorCount = 0;
        map.removeLayer(satelliteLayer);
        streetLayer.addTo(map);
        activeLayer = "street";
    }
    renderPanel();
}

function openRoute(mode = "driving") {
    const loc = getActiveLocation();
    const url = `https://www.google.com/maps/dir/?api=1&destination=${loc.lat},${loc.lon}&travelmode=${mode}`;
    window.open(url, "_blank", "noopener,noreferrer");
}

async function copyCoords() {
    const loc = getActiveLocation();
    const text = `${loc.name} (${loc.lat}, ${loc.lon})`;
    try {
        await navigator.clipboard.writeText(text);
        const btn = document.getElementById("copy-coords-btn");
        if (btn) {
            const oldText = btn.textContent;
            btn.textContent = "Kopyalandı!";
            setTimeout(() => (btn.textContent = oldText), 1500);
        }
    } catch {
        alert("Kopyalama başarısız: " + text);
    }
}

async function searchPlace() {
    const input = document.getElementById("cityInput");
    if (!input) return;
    const query = input.value.trim();
    if (!query) return;

    try {
        const res = await fetch(
            `https://nominatim.openstreetmap.org/search?format=json&limit=1&q=${encodeURIComponent(query)}`
        );
        const list = await res.json();
        if (!Array.isArray(list) || list.length === 0) {
            alert("Konum bulunamadı.");
            return;
        }
        const lat = parseFloat(list[0].lat);
        const lon = parseFloat(list[0].lon);

        if (searchMarker) map.removeLayer(searchMarker);
        searchMarker = L.circleMarker([lat, lon], {
            radius: 9,
            color: "#ffffff",
            weight: 2,
            fillColor: "#f59e0b",
            fillOpacity: 0.95
        }).addTo(map).bindPopup(list[0].display_name).openPopup();
        map.setView([lat, lon], 14);
    } catch {
        alert("Arama sırasında hata oluştu.");
    }
}

function renderPanel() {
    const panel = document.getElementById("info-panel");
    if (!panel) return;

    const loc = getActiveLocation();
    const isClosed = (loc.status || "").toLowerCase().includes("kapalı");
    const is247 = (loc.status || "").toLowerCase().includes("7/24");

    const buttonsHtml = LOCATIONS.map((item) => {
        const activeClass = item.id === activeLocationId ? "active" : "";
        return `<button type="button" class="map-loc-btn ${activeClass}" onclick="selectLocation('${item.id}')">${item.name}</button>`;
    }).join("");

    panel.innerHTML = `
        <div class="map-loc-tabs">${buttonsHtml}</div>
        <div class="map-info-head">
            <h3>${loc.name}</h3>
            <span class="map-status ${isClosed ? "closed" : "open"}">${is247 ? "7/24 Açık" : loc.status}</span>
        </div>
        <div class="map-info-meta">
            <div><strong>Tür:</strong> ${loc.category}</div>
            <div><strong>Adres:</strong> ${loc.address}</div>
            <div><strong>Saat:</strong> ${loc.hours}</div>
            <div><strong>Tel:</strong> ${loc.phone}</div>
            <div><strong>Hava:</strong> ${weatherSummary}</div>
        </div>
        <div class="map-actions">
            <button type="button" class="btn small ghost" onclick="openRoute('driving')">Araç</button>
            <button type="button" class="btn small ghost" onclick="openRoute('walking')">Yürüyüş</button>
            <button type="button" class="btn small ghost" onclick="openRoute('transit')">Toplu Taşıma</button>
            <button type="button" class="btn small ghost" id="copy-coords-btn" onclick="copyCoords()">Koordinat Kopyala</button>
            <button type="button" class="btn small" onclick="toggleLayer()">
                ${activeLayer === "street" ? "Uydu Görünümü" : "Harita Görünümü"}
            </button>
        </div>
    `;
}

document.addEventListener("DOMContentLoaded", () => {
    if (!document.getElementById("map")) return;
    initMap();
    renderPanel();
    fetchWeather();

    const searchBtn = document.getElementById("searchBtn");
    const cityInput = document.getElementById("cityInput");
    if (searchBtn) searchBtn.addEventListener("click", searchPlace);
    if (cityInput) {
        cityInput.addEventListener("keydown", (e) => {
            if (e.key === "Enter") searchPlace();
        });
    }
});