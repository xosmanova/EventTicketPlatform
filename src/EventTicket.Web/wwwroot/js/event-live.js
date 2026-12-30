// Keeps the remaining tickets on the event page up to date. The server checks them again on purchase.
(function () {
    const box = document.getElementById('tickets');
    const purchase = document.getElementById('purchase');
    const buyButton = document.getElementById('buy-button');
    const rows = [...box.querySelectorAll('[data-ticket-type]')];

    let isOnSale = true;
    let isBlocked = false;

    function update() {
        for (const row of rows) {
            const remaining = Number(row.dataset.remaining);
            const available = isOnSale && remaining > 0;
            const radio = row.querySelector('input');
            row.classList.toggle('disabled', !available);
            row.querySelector('[data-remaining-text]').textContent =
                remaining > 0 ? box.dataset.left.replace('{0}', remaining) : box.dataset.soldOut;
            if (radio) {
                radio.disabled = !available;
            }
        }

        const isSoldOut = rows.every(row => Number(row.dataset.remaining) <= 0);
        document.getElementById('sales-closed').hidden = isOnSale;
        document.getElementById('sold-out').hidden = !isOnSale || !isSoldOut;
        purchase.hidden = !isOnSale || isSoldOut;
        updateButton();
    }

    // Only changes the button when needed, because site.js disables it too while the form is being sent.
    function updateButton() {
        const selected = box.querySelector('input[type="radio"]:checked');
        const shouldBlock = purchase.hidden || (selected !== null && selected.disabled);
        if (buyButton && shouldBlock !== isBlocked) {
            buyButton.disabled = isBlocked = shouldBlock;
        }
    }

    function show(availability) {
        // Null: the event is not on sale any more.
        isOnSale = availability !== null && availability.isOnSale;
        if (availability !== null) {
            const remaining = new Map(availability.ticketTypes.map(type => [type.id, type.remaining]));
            for (const row of rows) {
                row.dataset.remaining = remaining.get(Number(row.dataset.ticketType)) ?? 0;
            }
        }
        update();

        // For seat-map.js, on the pages of events with reserved seating.
        if (availability !== null && availability.seats) {
            document.dispatchEvent(new CustomEvent('seatschanged', { detail: availability.seats }));
        }
    }

    box.addEventListener('change', updateButton);

    // site.js enables the button when the page is shown again.
    window.addEventListener('pageshow', function () {
        isBlocked = false;
        updateButton();
    });

    const follower = realtime.createFollower(show);
    realtime.connect(
        box.dataset.hub,
        { TicketsChanged: follower.onMessage },
        connection => follower.join(connection, 'JoinEvent', Number(box.dataset.event)));
})();
