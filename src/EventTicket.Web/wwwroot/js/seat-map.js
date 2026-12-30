// The seat map of an event with reserved seating. The server decides who gets a seat; this only shows it.
// event-live.js receives the live updates and passes them on with the event "seatschanged".
(function () {
    const box = document.getElementById('seat-map');
    const form = box.closest('form');
    const text = box.dataset;
    const canSelect = text.canSelect === 'true';
    const message = document.getElementById('seat-message');
    const countdown = document.getElementById('seat-countdown');
    const list = document.getElementById('seat-list');
    const formatAzn = value =>
        value.toLocaleString(document.documentElement.lang, { minimumFractionDigits: 2, maximumFractionDigits: 2 }) + ' AZN';

    // Holds end after a number of seconds and not at a time, because the clock of this device can be wrong.
    const deadline = seconds => Date.now() + seconds * 1000;

    const rows = [...box.querySelectorAll('.seat-row')].map(row => [...row.querySelectorAll('[data-seat]')]);
    const buttons = new Map(rows.flat().map(button => [Number(button.dataset.seat), button]));

    let sold = new Set();
    let held = new Map(); // Everybody's holds: seat id -> deadline.
    let mine = new Map(); // The seats of this user: seat id -> { id, name, ticketTypeName, price, deadline }.
    let focused = null;
    let warned = false;
    let queue = Promise.resolve();

    const fill = (template, value) => template.replace('{0}', () => value);

    function say(words, isError) {
        if (message) {
            message.textContent = words;
            message.classList.toggle('text-danger', Boolean(isError));
        }
    }

    function statusOf(id, button) {
        if (sold.has(id)) {
            return 'sold';
        }
        if (mine.has(id)) {
            return 'selected';
        }
        if (!button.closest('.seat-row').dataset.type) {
            return 'off';
        }
        return held.get(id) > Date.now() ? 'held' : 'free';
    }

    function nameOf(button) {
        return text.label
            .replace('{0}', () => button.closest('.seat-section').dataset.section)
            .replace('{1}', () => button.closest('.seat-row').dataset.row)
            .replace('{2}', () => button.textContent);
    }

    function render() {
        for (const [id, button] of buttons) {
            const status = statusOf(id, button);
            if (button.dataset.status === status) {
                continue;
            }

            const { type, price } = button.closest('.seat-row').dataset;
            const words = {
                free: text.statusFree, selected: text.statusSelected, held: text.statusHeld,
                sold: text.statusSold, off: text.statusOff
            }[status];
            button.dataset.status = status;
            button.title = [nameOf(button), type, type && price, words].filter(Boolean).join(' · ');
            button.setAttribute('aria-label', button.title);
            // Not "disabled", so that people using a keyboard or a screen reader can still find out what it is.
            button.setAttribute('aria-disabled', String(!canSelect || (status !== 'free' && status !== 'selected')));
            button.setAttribute('aria-pressed', String(status === 'selected'));
        }
    }

    function renderSelection() {
        const seats = [...mine.values()];
        document.getElementById('seat-none').hidden = seats.length > 0;
        document.getElementById('seat-selection').hidden = seats.length === 0;
        document.getElementById('seat-time').hidden = seats.length === 0;
        document.getElementById('seat-total').textContent = formatAzn(seats.reduce((sum, seat) => sum + seat.price, 0));

        list.replaceChildren(...seats.map(seat => {
            const item = document.createElement('li');
            item.className = 'list-group-item d-flex justify-content-between align-items-center gap-2';

            const label = document.createElement('span');
            label.textContent = seat.name;
            const details = document.createElement('small');
            details.className = 'd-block text-secondary';
            details.textContent = `${seat.ticketTypeName} · ${formatAzn(seat.price)}`;
            label.append(details);

            const input = document.createElement('input');
            input.type = 'hidden';
            input.name = 'Purchase.SeatIds';
            input.value = seat.id;

            const remove = document.createElement('button');
            remove.type = 'button';
            remove.className = 'btn-close';
            remove.setAttribute('aria-label', fill(text.textRemove, seat.name));
            remove.addEventListener('click', function () {
                buttons.get(seat.id)?.focus({ preventScroll: true });
                toggle(seat.id);
            });

            item.append(label, input, remove);
            return item;
        }));

        // discount.js calculates the price again.
        form.dispatchEvent(new Event('change'));
        tick();
    }

    function setMine(seats) {
        mine = new Map(seats.map(seat => [seat.id, { ...seat, deadline: deadline(seat.secondsLeft) }]));
        render();
        renderSelection();
    }

    function setState(state) {
        sold = new Set(state.sold);
        held = new Map(state.held.map(hold => [hold.id, deadline(hold.secondsLeft)]));
        drop(seat => sold.has(seat.id), text.textLost);
        render();
    }

    /** Takes seats out of the selection that the user has lost. */
    function drop(isLost, template) {
        const lost = [...mine.values()].filter(isLost);
        if (lost.length === 0) {
            return;
        }
        for (const seat of lost) {
            mine.delete(seat.id);
            held.delete(seat.id);
        }
        render();
        renderSelection();
        say(fill(template, lost.map(seat => seat.name).join('; ')), true);
    }

    function tick() {
        const now = Date.now();
        drop(seat => seat.deadline <= now, text.textExpired);

        const expired = [...held].filter(([, end]) => end <= now);
        if (expired.length > 0) {
            expired.forEach(([id]) => held.delete(id));
            render();
        }

        // Every seat has its own time. The first one that ends counts.
        if (mine.size > 0) {
            const seconds = Math.max(0, Math.ceil((Math.min(...[...mine.values()].map(seat => seat.deadline)) - now) / 1000));
            countdown.textContent = `${Math.floor(seconds / 60)}:${String(seconds % 60).padStart(2, '0')}`;
            countdown.classList.toggle('text-danger', seconds <= 60);
            if (seconds <= 60 && !warned) {
                say(text.textMinute, true);
            }
            warned = seconds <= 60;
        }
    }

    /** One request after the other, so an older answer can never replace a newer one. */
    function toggle(id) {
        const button = buttons.get(id);
        if (button.getAttribute('aria-busy') === 'true') {
            return;
        }
        button.setAttribute('aria-busy', 'true');
        queue = queue.then(() => send(id, button)).finally(() => button.removeAttribute('aria-busy'));
    }

    async function send(id, button) {
        const release = mine.has(id);
        const body = new FormData();
        body.append('seatId', id);
        body.append('__RequestVerificationToken', form.querySelector('[name="__RequestVerificationToken"]').value);

        let error = text.textError;
        try {
            const response = await fetch(release ? text.releaseUrl : text.holdUrl, {
                method: 'POST',
                body,
                // With this header, an expired login gives a 401 instead of the login page.
                headers: { 'X-Requested-With': 'XMLHttpRequest' }
            });
            if (response.status === 401) {
                window.location.href = text.loginUrl;
                return;
            }

            const result = await response.json();
            if (response.ok) {
                // The live update can come later than this answer.
                if (release) {
                    held.delete(id);
                }
                setMine(result);
                say(fill(release ? text.textReleased : text.textSelected, nameOf(button)));
                return;
            }
            error = result.error || error;
        } catch {
            // Keeps the general message.
        }
        say(error, true);
    }

    function focusSeat(button) {
        if (focused) {
            focused.tabIndex = -1;
        }
        focused = button;
        button.tabIndex = 0;
    }

    /** The seat of another row that is the nearest one to the left or right. */
    function nearest(row, button) {
        const center = element => element.offsetLeft + element.offsetWidth / 2;
        return row.reduce((best, seat) =>
            Math.abs(center(seat) - center(button)) < Math.abs(center(best) - center(button)) ? seat : best);
    }

    box.addEventListener('click', function (event) {
        const button = event.target.closest('[data-seat]');
        if (!button || !canSelect) {
            return;
        }
        const id = Number(button.dataset.seat);
        const status = statusOf(id, button);
        if (status === 'free' || status === 'selected') {
            toggle(id);
        } else {
            say(button.title, true);
        }
    });

    box.addEventListener('focusin', function (event) {
        const button = event.target.closest('[data-seat]');
        if (button) {
            focusSeat(button);
        }
    });

    // Only one seat is in the tab order. The arrow keys move between the seats.
    box.addEventListener('keydown', function (event) {
        const button = event.target.closest('[data-seat]');
        if (!button || event.altKey || event.ctrlKey || event.metaKey) {
            return;
        }
        const rowIndex = rows.findIndex(row => row.includes(button));
        const row = rows[rowIndex];
        const index = row.indexOf(button);
        const target = {
            ArrowLeft: () => row[index - 1],
            ArrowRight: () => row[index + 1],
            ArrowUp: () => rows[rowIndex - 1] && nearest(rows[rowIndex - 1], button),
            ArrowDown: () => rows[rowIndex + 1] && nearest(rows[rowIndex + 1], button),
            Home: () => row[0],
            End: () => row[row.length - 1]
        }[event.key];
        if (target) {
            event.preventDefault();
            target()?.focus();
        }
    });

    // Runs before site.js disables the button.
    form.addEventListener('submit', function (event) {
        // Without this check, a user without a confirmed address could not ask for a new email here.
        if (canSelect && mine.size === 0) {
            event.preventDefault();
            say(text.textNone, true);
        }
    });

    document.addEventListener('seatschanged', event => setState(event.detail));

    // After a purchase, "back" would show the page with the seats from before.
    window.addEventListener('pageshow', function (event) {
        if (event.persisted) {
            window.location.reload();
        }
    });

    setState(JSON.parse(text.state));
    focusSeat([...buttons.values()].find(button => button.dataset.status === 'free') ?? rows[0][0]);
    if (canSelect) {
        setMine(JSON.parse(text.selected));
    }
    setInterval(tick, 1000);

    // On a small screen, start in the middle of the stage.
    box.scrollLeft = (box.scrollWidth - box.clientWidth) / 2;
})();
