// The share buttons of the event page.
(function () {
    const section = document.getElementById('share');
    const nativeButton = document.getElementById('share-native');
    const networks = document.getElementById('share-networks');
    const { title, url, copyPrompt } = section.dataset;

    function useShareSheet(isUsed) {
        nativeButton.hidden = !isUsed;
        networks.hidden = isUsed;
    }

    // Some desktop browsers have a share sheet too, but there the network buttons are more useful.
    const isTouchDevice = window.matchMedia('(hover: none) and (pointer: coarse)').matches;
    useShareSheet(isTouchDevice && typeof navigator.share === 'function');

    nativeButton.addEventListener('click', async function () {
        try {
            await navigator.share({ title: title, url: url });
        } catch (error) {
            // AbortError means that the user closed the sheet.
            if (error.name !== 'AbortError') {
                useShareSheet(false);
            }
        }
    });

    document.getElementById('share-copy').addEventListener('click', async function () {
        try {
            await navigator.clipboard.writeText(url);
            bootstrap.Toast.getOrCreateInstance(document.getElementById('share-toast')).show();
        } catch {
            // The clipboard needs HTTPS and permission. Without them, the user can copy the link by hand.
            window.prompt(copyPrompt, url);
        }
    });
})();
