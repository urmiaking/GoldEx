// Historical URL for old cached shells. Current shells load the shared updater
// directly. Do not start a second controllerchange listener or force a reload.
window.swEvents ??= {
    startListening() {
        if (window.__goldExPwaUpdateInitialized || document.querySelector('script[data-gex-pwa-loader]')) return;
        const script = document.createElement('script');
        script.dataset.gexPwaLoader = '';
        script.src = new URL('_content/GoldEx.Client.Components/js/pwa-update.js', document.baseURI).href;
        document.head.append(script);
    }
};