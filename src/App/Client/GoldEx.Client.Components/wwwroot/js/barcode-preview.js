// offsetWidth and offsetHeight give the label's unscaled CSS pixel size.
export function fit(canvas) {
    const label = canvas.querySelector('.tag-body');
    if (!label?.offsetWidth || !label.offsetHeight) return 1;
    const scale = Math.min((canvas.clientWidth - 18) / label.offsetWidth,
        (canvas.clientHeight - 18) / label.offsetHeight);
    return Math.max(0.1, Math.min(4, Math.floor(scale * 100) / 100));
}
