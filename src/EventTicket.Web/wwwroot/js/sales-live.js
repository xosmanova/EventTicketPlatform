// Keeps the sold and checked-in tickets on the manager's sales and check-in pages up to date.
(function () {
    const boxes = [...document.querySelectorAll('[data-live-sales]')];
    if (boxes.length === 0) {
        return;
    }

    const formatAzn = value =>
        value.toLocaleString(document.documentElement.lang, { minimumFractionDigits: 2, maximumFractionDigits: 2 }) + ' AZN';

    /** Returns whether the text was different. */
    function setText(parent, name, text) {
        const element = parent.querySelector(`[data-live="${name}"]`);
        if (!element || element.textContent === text) {
            return false;
        }

        element.textContent = text;
        return true;
    }

    function createFollower(box) {
        return realtime.createFollower(function (sales) {
            // Null: not an event of this manager.
            if (sales === null) {
                return;
            }

            for (const type of sales.ticketTypes) {
                setText(box, `sold-${type.id}`, `${type.sold} / ${type.quantity}`);
                setText(box, `revenue-${type.id}`, formatAzn(type.revenue));
            }
            setText(box, 'sold', String(sales.sold));
            setText(box, 'revenue', formatAzn(sales.revenue));

            // The list of attendees is not live. This text has both counts, so it changes whenever the list does.
            const checkedIn = box.dataset.checkedIn.replace('{0}', sales.checkedIn).replace('{1}', sales.sold);
            const note = box.querySelector('[data-live-note]');
            if (setText(box, 'checked-in', checkedIn) && note) {
                note.hidden = false;
            }
        });
    }

    const followers = new Map(boxes.map(box => [Number(box.dataset.liveSales), createFollower(box)]));

    realtime.connect(
        boxes[0].dataset.hub,
        { SalesChanged: sales => followers.get(sales.eventId)?.onMessage(sales) },
        connection => Promise.all([...followers].map(([id, follower]) => follower.join(connection, 'JoinSales', id))));
})();
