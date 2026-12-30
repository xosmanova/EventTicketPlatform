// Shows the notifications of admins and managers as toasts, and the number of waiting events to admins.
(function () {
    const container = document.getElementById('notifications');
    const pendingBadge = document.getElementById('pending-count'); // Only on the admin pages.

    function create(tag, className, text) {
        const element = document.createElement(tag);
        element.className = className;
        // Titles and reasons are written by users, so they are never used as HTML.
        element.textContent = text ?? '';
        return element;
    }

    function showToast(notification) {
        const toast = create('div', 'toast bg-body border-' + notification.color);
        toast.setAttribute('role', 'status');

        const close = create('button', 'btn-close ms-2');
        close.type = 'button';
        close.dataset.bsDismiss = 'toast';
        close.setAttribute('aria-label', container.dataset.close);

        const header = create('div', 'toast-header');
        header.append(create('strong', 'me-auto text-break', notification.title), close);

        const link = create('a', '', notification.linkText);
        link.href = notification.url;

        const body = create('div', 'toast-body');
        body.append(create('p', 'mb-2 text-break', notification.text), link);

        toast.append(header, body);
        toast.addEventListener('hidden.bs.toast', () => toast.remove());
        container.append(toast);
        new bootstrap.Toast(toast, { delay: 15000 }).show();
    }

    const follower = realtime.createFollower(function (count) {
        pendingBadge.textContent = count;
        pendingBadge.hidden = count === 0;
    });

    realtime.connect(
        container.dataset.hub,
        {
            Notify: showToast,
            PendingCountChanged: count => pendingBadge && follower.onMessage(count)
        },
        async connection => pendingBadge && follower.join(connection, 'GetPendingCount'));
})();
