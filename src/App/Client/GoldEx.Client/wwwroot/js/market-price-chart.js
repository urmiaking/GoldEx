const listeners = new WeakMap();

export function attach(plot, points, unit) {
    if (!plot || !points.length) return;
    detach(plot);

    const inspection = plot.querySelector("[data-inspection]");
    const announcement = plot.querySelector("[data-inspection-announcement]");
    const values = ["date", "open", "high", "low", "close"]
        .map(field => [field, inspection.querySelector(`[data-point-${field}]`)])
        .filter(([, element]) => element);
    const controller = new AbortController();
    const options = { signal: controller.signal };
    let selected = -1;
    let capturedPointer;
    let announced = -1;

    function show(index, announce = false) {
        const point = points[index];
        if (index !== selected) {
            for (const [field, element] of values) element.textContent = point[field];
            inspection.style.setProperty("--point-x", `${point.x * 100}%`);
            inspection.style.setProperty("--point-y", `${point.y * 100}%`);
            inspection.dataset.tooltipSide = point.x > 0.53 ? "left" : "right";
            inspection.hidden = false;
            selected = index;
        }
        if (announce && index !== announced) {
            const candle = values.some(([field]) => field === "open");
            const opening = candle ? `بازگشایی ${point.open}، بیشترین ${point.high}، کمترین ${point.low}، ` : "";
            announcement.textContent = `${point.date}، ${opening}پایانی ${point.close} ${unit}`;
            announced = index;
        }
    }

    function hide() {
        inspection.hidden = true;
        announcement.textContent = "";
        selected = announced = -1;
    }

    function selectAt(event) {
        const bounds = plot.getBoundingClientRect();
        if (!bounds.width) return;

        const x = (event.clientX - bounds.left) / bounds.width;
        let left = 0;
        let right = points.length - 1;
        while (left < right) {
            const middle = (left + right) >> 1;
            const midpoint = (points[middle].x + points[middle + 1].x) / 2;
            if (x <= midpoint) right = middle;
            else left = middle + 1;
        }
        show(left);
    }

    plot.addEventListener("pointermove", event => {
        if (event.pointerType === "mouse" || capturedPointer === event.pointerId) selectAt(event);
    }, options);
    plot.addEventListener("pointerdown", event => {
        if (event.pointerType === "mouse") return;
        if (!event.isPrimary) return;
        capturedPointer = event.pointerId;
        plot.setPointerCapture(event.pointerId);
        selectAt(event);
    }, options);
    plot.addEventListener("pointerleave", event => {
        if (event.pointerType === "mouse") hide();
    }, options);
    for (const name of ["pointerup", "pointercancel", "lostpointercapture"]) {
        plot.addEventListener(name, event => {
            if (capturedPointer !== event.pointerId) return;
            capturedPointer = undefined;
            hide();
        }, options);
    }
    plot.addEventListener("contextmenu", event => {
        if (capturedPointer !== undefined) event.preventDefault();
    }, options);
    plot.addEventListener("focus", () => {
        if (plot.matches(":focus-visible")) show(points.length - 1, true);
    }, options);
    plot.addEventListener("blur", hide, options);
    plot.addEventListener("keydown", event => {
        const index = selected >= 0 ? selected : points.length - 1;
        const last = points.length - 1;
        switch (event.key) {
            case "ArrowLeft": show(Math.max(index - 1, 0), true); break;
            case "ArrowRight": show(Math.min(index + 1, last), true); break;
            case "Home": show(0, true); break;
            case "End": show(last, true); break;
            case "Escape": hide(); break;
            default: return;
        }
        event.preventDefault();
    }, options);
    listeners.set(plot, controller);
}

export function detach(plot) {
    if (!plot) return;
    listeners.get(plot)?.abort();
    listeners.delete(plot);
}
