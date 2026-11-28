window.swEvents = {
    startListening: function (blazorReady) {
        if ('serviceWorker' in navigator) {
            navigator.serviceWorker.register('service-worker.js', { updateViaCache: 'none' })
                .then(reg => {
                    reg.addEventListener('updatefound', async () => {
                        const installingWorker = reg.installing;
                        if (installingWorker) {
                            try {
                                await blazorReady;
                                await DotNet.invokeMethodAsync('GoldEx.Client.Components', 'OnServiceWorkerInstalling');
                            } catch { /* The update can proceed without the optional toast. */ }
                        }
                    });
                });

            // Listen for the new Service Worker taking control, then reload automatically
            let refreshing = false;
            navigator.serviceWorker.addEventListener('controllerchange', () => {
                if (!refreshing) {
                    refreshing = true;
                    window.location.reload();
                }
            });
        }

        // ---- PWA install state ----
        window.deferredInstallPrompt = null;
        window.canInstallPwa = false;

        window.addEventListener('beforeinstallprompt', function (e) {
            e.preventDefault();
            window.deferredInstallPrompt = e;
            window.canInstallPwa = true;
        });
    }
};

window.getPwaState = function () {
    return !!window.canInstallPwa;
};

window.installPwa = async function () {
    if (!window.deferredInstallPrompt) {
        return false;
    }

    const promptEvent = window.deferredInstallPrompt;
    window.deferredInstallPrompt = null;
    window.canInstallPwa = false;

    await promptEvent.prompt();
    const result = await promptEvent.userChoice;
    return result.outcome === 'accepted';
};

window.isPwaMode = function () {
    // iOS
    if (window.navigator.standalone === true) {
        return true;
    }

    // سایر مرورگرها
    if (window.matchMedia && window.matchMedia('(display-mode: standalone)').matches) {
        return true;
    }
    if (window.matchMedia && window.matchMedia('(display-mode: fullscreen)').matches) {
        return true;
    }
    if (window.matchMedia && window.matchMedia('(display-mode: minimal-ui)').matches) {
        return true;
    }

    return false;
};
