// Prevents a double click from submitting the same form (and buying tickets) twice.
$(document).on('submit', 'form[data-submit-once]', function (event) {
    if (!event.isDefaultPrevented()) {
        $(this).find('button[type="submit"]').prop('disabled', true);
    }
});

// Re-enable the buttons when the browser restores the page from its back/forward cache.
$(window).on('pageshow', function () {
    $('form[data-submit-once] button[type="submit"]').prop('disabled', false);
});

// Asks for confirmation before submitting forms that cannot be undone.
$(document).on('submit', 'form[data-confirm]', function () {
    return window.confirm(this.dataset.confirm);
});
