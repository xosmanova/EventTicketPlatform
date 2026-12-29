// Saves or removes a favorite without reloading the page.
document.addEventListener('submit', async function (event) {
    const form = event.target;
    if (!form.matches('form[data-favorite]')) {
        return;
    }

    event.preventDefault();
    if (form.dataset.busy) {
        return;
    }

    const button = form.querySelector('button');
    const isFavorite = button.getAttribute('aria-pressed') !== 'true';
    const data = new FormData(form);
    data.set('isFavorite', isFavorite);

    form.dataset.busy = 'true';
    try {
        const response = await fetch(form.action, {
            method: 'POST',
            body: data,
            // With this header, an expired login gives a 401 instead of the login page.
            headers: { 'X-Requested-With': 'XMLHttpRequest' }
        });

        if (response.status === 401) {
            window.location.href = form.dataset.loginUrl;
            return;
        }
        if (!response.ok) {
            throw new Error('Request failed with status ' + response.status);
        }

        button.setAttribute('aria-pressed', isFavorite);
    } catch {
        window.alert('Your favorites could not be updated. Reload the page and try again.');
    } finally {
        delete form.dataset.busy;
    }
});
