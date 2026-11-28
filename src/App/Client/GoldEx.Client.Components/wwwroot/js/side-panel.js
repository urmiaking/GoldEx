// Mkx-style native modal; browser modality owns focus containment and background inertness.
export function bind(panel, closeSelector = '[data-panel-close]') {
    let previousFocus;
    const release = () => {
        if (panel.open) return;
        document.documentElement.classList.remove('gex-notifications-open');
        if (previousFocus?.isConnected) previousFocus.focus({ preventScroll: true });
        previousFocus = null;
    };
    const close = () => { if (panel.open) panel.close(); release(); };
    const open = () => {
        if (panel.open) return;
        previousFocus = document.activeElement;
        for (const popover of document.querySelectorAll('.gex-palette-sheet:popover-open')) popover.hidePopover();
        panel.showModal();
        document.documentElement.classList.add('gex-notifications-open');
    };
    const click = event => {
        if (event.target.closest(closeSelector)) { close(); return; }
        if (event.target !== panel) return;
        const bounds = panel.getBoundingClientRect();
        if (event.clientX < bounds.left || event.clientX > bounds.right || event.clientY < bounds.top || event.clientY > bounds.bottom) close();
    };
    panel.addEventListener('click', click);
    panel.addEventListener('close', release);
    return { open, close, dispose() { close(); panel.removeEventListener('click', click); panel.removeEventListener('close', release); } };
}
