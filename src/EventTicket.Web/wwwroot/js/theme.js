// The light and dark theme. Runs in the <head>, before the page is painted, so there is no flash of the wrong theme.
(function () {
    const storageKey = 'theme';
    const root = document.documentElement;
    const systemDark = window.matchMedia('(prefers-color-scheme: dark)');

    // Kept in a variable too, because the browser can block localStorage.
    let choice = null;

    function readChoice() {
        try {
            const saved = localStorage.getItem(storageKey);
            choice = saved === 'light' || saved === 'dark' ? saved : null;
        } catch {
            // Without storage, the choice only lasts until the next page.
        }
    }

    function saveChoice(theme) {
        choice = theme;
        try {
            localStorage.setItem(storageKey, theme);
        } catch {
            // See readChoice.
        }
    }

    function apply() {
        const theme = choice ?? (systemDark.matches ? 'dark' : 'light');
        const isChanged = root.dataset.bsTheme !== theme;
        root.dataset.bsTheme = theme;

        document.querySelectorAll('[data-theme-toggle]').forEach(function (button) {
            button.setAttribute('aria-pressed', theme === 'dark');
        });

        if (isChanged) {
            document.dispatchEvent(new CustomEvent('themechange'));
        }
    }

    readChoice();
    apply();

    // The button does not exist yet when this script runs.
    document.addEventListener('DOMContentLoaded', apply);

    document.addEventListener('click', function (event) {
        if (event.target.closest('[data-theme-toggle]')) {
            saveChoice(root.dataset.bsTheme === 'dark' ? 'light' : 'dark');
            apply();
        }
    });

    // Without a choice, the page follows the system while it is open.
    systemDark.addEventListener('change', apply);

    // The back button can restore a page from before the choice was made.
    window.addEventListener('pageshow', function (event) {
        if (event.persisted) {
            readChoice();
            apply();
        }
    });
})();
