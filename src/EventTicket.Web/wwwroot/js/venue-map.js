// Shows the venue of an event on a map.
(function () {
    const element = document.getElementById('venue-map');
    const position = [Number(element.dataset.latitude), Number(element.dataset.longitude)];

    // The mouse wheel keeps scrolling the page; the map has zoom buttons.
    const map = L.map(element, { scrollWheelZoom: false }).setView(position, 15);

    L.tileLayer('https://tile.openstreetmap.org/{z}/{x}/{y}.png', {
        maxZoom: 19,
        attribution: '&copy; <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a> contributors'
    }).addTo(map);

    // Leaflet treats popup strings as HTML, so the name is added as plain text.
    const name = document.createElement('strong');
    name.textContent = element.dataset.name;
    L.marker(position, { alt: element.dataset.name }).addTo(map).bindPopup(name);
})();
