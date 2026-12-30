// Sets the ticket type of all rows of a section at once. Rows with sold seats are disabled and stay as they are.
for (const section of document.querySelectorAll('[data-seat-section]')) {
    const box = section.querySelector('[data-whole-section]');
    const all = box.querySelector('select');
    box.hidden = false;

    all.addEventListener('change', function () {
        for (const select of section.querySelectorAll('select[name]:not(:disabled)')) {
            select.value = all.value;
        }
    });
}
