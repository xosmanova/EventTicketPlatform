// Shows the discounted price before buying. The server checks the code and calculates the price again on purchase.
(function () {
    const box = document.getElementById('discount');
    const form = box.closest('form');
    const input = box.querySelector('input');
    const message = document.getElementById('discount-message');
    const summary = document.getElementById('discount-summary');
    const formatAzn = value =>
        value.toLocaleString('en-US', { minimumFractionDigits: 2, maximumFractionDigits: 2 }) + ' AZN';

    let isApplied = false;
    let lastRequest = 0;

    function showError(text) {
        summary.hidden = true;
        message.textContent = text;
    }

    function reset() {
        lastRequest++; // An answer that is still on its way is out of date.
        isApplied = false;
        showError('');
    }

    async function apply() {
        if (!input.value.trim()) {
            reset();
            return;
        }

        const request = ++lastRequest;
        isApplied = true;
        let error = 'The code could not be checked. Try again.';
        let price = null;

        try {
            const response = await fetch(box.dataset.url, {
                method: 'POST',
                body: new FormData(form),
                // With this header, an expired login gives a 401 instead of the login page.
                headers: { 'X-Requested-With': 'XMLHttpRequest' }
            });
            if (response.status === 401) {
                window.location.href = box.dataset.loginUrl;
                return;
            }

            const result = await response.json();
            if (response.ok) {
                price = result;
            } else {
                error = result.error || error;
            }
        } catch {
            // Keeps the general message.
        }

        if (request !== lastRequest) {
            return;
        }
        if (!price) {
            showError(error);
            return;
        }

        message.textContent = '';
        for (const name of ['subtotal', 'discount', 'total']) {
            summary.querySelector(`[data-price="${name}"]`).textContent =
                (name === 'discount' ? '−' : '') + formatAzn(price[name]);
        }
        summary.hidden = false;
    }

    box.querySelector('button').addEventListener('click', apply);
    input.addEventListener('input', reset);

    // Enter in this field checks the code. Without this it would buy the tickets.
    input.addEventListener('keydown', function (event) {
        if (event.key === 'Enter') {
            event.preventDefault();
            apply();
        }
    });

    // Another ticket type or quantity changes the price.
    form.addEventListener('change', function (event) {
        if (isApplied && event.target !== input) {
            apply();
        }
    });
})();
