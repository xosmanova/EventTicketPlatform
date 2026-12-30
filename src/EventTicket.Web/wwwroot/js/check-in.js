(function () {
    const form = document.getElementById('check-in-form');
    const codeInput = form.querySelector('input[name="code"]');
    const result = document.getElementById('check-in-result');
    const cameraButton = document.getElementById('camera-button');
    const cameraError = document.getElementById('camera-error');

    // The camera sees the same code many times per second, so repeats are ignored for a while.
    const repeatDelayMs = 5000;
    let lastCode = null;
    let lastCodeTime = 0;
    let isBusy = false;

    async function submitCode() {
        if (isBusy) {
            return;
        }

        isBusy = true;
        try {
            const response = await fetch(form.action, {
                method: 'POST',
                body: new FormData(form),
                headers: { 'X-Requested-With': 'XMLHttpRequest' }
            });
            if (!response.ok) {
                throw new Error('Request failed with status ' + response.status);
            }
            result.innerHTML = await response.text();
            codeInput.value = '';
        } catch {
            const message = document.createElement('div');
            message.className = 'alert alert-danger';
            message.textContent = form.dataset.error;
            result.replaceChildren(message);
        } finally {
            isBusy = false;
        }
    }

    form.addEventListener('submit', function (event) {
        event.preventDefault();
        submitCode();
    });

    function onScan(code) {
        const now = Date.now();
        const isRepeat = code === lastCode && now - lastCodeTime < repeatDelayMs;
        if (code === lastCode) {
            lastCodeTime = now;
        }
        if (isBusy || isRepeat) {
            return;
        }

        lastCode = code;
        lastCodeTime = now;
        codeInput.value = code;
        submitCode();
    }

    const scanner = new Html5Qrcode('scanner');

    cameraButton.addEventListener('click', async function () {
        cameraButton.disabled = true;
        cameraError.textContent = '';
        try {
            if (scanner.isScanning) {
                await scanner.stop();
            } else {
                await scanner.start({ facingMode: 'environment' }, { fps: 10, qrbox: 250 }, onScan);
            }
        } catch {
            cameraError.textContent = cameraError.dataset.error;
        }
        cameraButton.textContent = scanner.isScanning ? cameraButton.dataset.stop : cameraButton.dataset.start;
        cameraButton.disabled = false;
    });
})();
