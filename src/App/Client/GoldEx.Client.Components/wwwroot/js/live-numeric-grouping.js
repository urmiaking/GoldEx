(() => {
    'use strict';
    function normalize(ch) {
        if (/[۰-۹]/.test(ch)) return String(ch.charCodeAt(0) - 0x6f0);
        if (/[٠-٩]/.test(ch)) return String(ch.charCodeAt(0) - 0x660);
        if (ch === '٫') return '.';
        if (ch === '−') return '-';
        return ch;
    }

    function formatEdit(value, start, end = start) {
        const strip = s => Array.from(s, normalize).join('').replace(/[,٬\u00a0\u202f ]/g, '');
        const plain = strip(value);
        // Do not silently discard invalid characters from a financial amount.
        if (!/^-?\d*(?:\.\d*)?$/.test(plain)) return { value, start, end };
        const [whole, fraction] = plain.split('.');
        const formatted = whole.replace(/\B(?=(\d{3})+(?!\d))/g, ',') +
            (fraction === undefined ? '' : '.' + fraction);
        function position(offset) {
            const length = strip(value.slice(0, offset)).length;
            if (!length) return 0;
            let i = 0, seen = 0;
            while (i < formatted.length && seen < length) {
                if (formatted[i++] !== ',') seen++;
            }
            if (/[,٬]/.test(value[offset - 1] || '') && formatted[i] === ',') i++;
            return i;
        }
        return { value: formatted, start: position(start), end: position(end) };
    }

    if (typeof module !== 'undefined' && module.exports) module.exports = { formatEdit };
    if (typeof document === 'undefined' || globalThis.goldexLiveGrouping) return;
    globalThis.goldexLiveGrouping = true;
    const optedIn = el => el instanceof HTMLInputElement && el.type === 'text' && el.closest('[data-live-grouping="true"]');
    function apply(el) {
        const { value, start, end } = formatEdit(el.value, el.selectionStart, el.selectionEnd);
        if (el.value === value) return;
        const direction = el.selectionDirection;
        el.value = value;
        el.setSelectionRange(start, end, direction);
    }
    document.addEventListener('input', e => {
        if (!e.isComposing && optedIn(e.target)) apply(e.target);
    }, true);
    document.addEventListener('compositionend', e => {
        if (optedIn(e.target)) apply(e.target);
    }, true);
    document.addEventListener('beforeinput', e => {
        const el = e.target;
        if (!e.cancelable || !optedIn(el) || el.selectionStart !== el.selectionEnd) return;
        const p = el.selectionStart;
        // A generated comma is not a digit. Delete across it rather than
        // letting grouping reinsert it and make Delete/Backspace appear stuck.
        if (e.inputType === 'deleteContentBackward' && el.value[p - 1] === ',')
            el.setSelectionRange(p - 1, p - 1);
        else if (e.inputType === 'deleteContentForward' && el.value[p] === ',')
            el.setSelectionRange(p + 1, p + 1);
    }, true);
})();
