// Offers reserved seating only for venues with a seating plan. The server checks it again.
(function () {
    const box = document.getElementById('seating');
    const venue = document.getElementById('Form_VenueId');
    const reserved = document.getElementById('seating-reserved');
    const general = document.getElementById('seating-general');
    const venues = box.dataset.venues.split(',');

    function update() {
        reserved.disabled = !venues.includes(venue.value);
        if (reserved.disabled && reserved.checked) {
            general.checked = true;
        }
    }

    venue.addEventListener('change', update);
    update();
})();
