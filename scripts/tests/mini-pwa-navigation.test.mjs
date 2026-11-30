import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { runInNewContext } from 'node:vm';

const asset = name => readFileSync(new URL(
    '../../src/Calculator/Client/GoldEx.Calculator.Client/wwwroot/' + name,
    import.meta.url), 'utf8');

test('Mini worker activation keeps the open calculator document and its draft', async () => {
    const listeners = new Map();
    let registrations = 0, reloads = 0;
    const worker = {
        addEventListener: (event, handler) => listeners.set(event, handler),
        register: async () => {
            registrations++;
            return { addEventListener() {} };
        }
    };
    const window = { addEventListener() {}, location: { reload: () => reloads++ } };
    runInNewContext(asset('sw-events.js'), { window, navigator: { serviceWorker: worker } });

    window.swEvents.startListening(Promise.resolve());
    await Promise.resolve();
    listeners.get('controllerchange')?.();
    listeners.get('controllerchange')?.();

    assert.equal(registrations, 1);
    assert.equal(reloads, 0);
});

test('Mini precaches the new version without taking over open tabs during install', async () => {
    const listeners = new Map(), precached = [];
    let skipWaitingCalls = 0;
    class Request {
        constructor(url) { this.url = url; }
    }
    const self = {
        assetsManifest: { version: 'next', assets: [{ url: 'css/mini-workspace.css' }] },
        addEventListener: (event, handler) => listeners.set(event, handler),
        importScripts() {},
        skipWaiting: () => skipWaitingCalls++
    };
    const caches = { open: async () => ({ add: async request => precached.push(request.url) }) };
    runInNewContext(asset('service-worker.published.js'), { self, caches, Request });

    let installation;
    listeners.get('install')({ waitUntil: task => { installation = task; } });
    await installation;

    assert.deepEqual(precached, ['css/mini-workspace.css', '/']);
    assert.equal(skipWaitingCalls, 0);
});

test('Mini route motion matches enterprise reveal and keeps the navigation rail stable', () => {
    const css = asset('css/mini-workspace.css');
    const layout = readFileSync(new URL('../../src/Calculator/Client/GoldEx.Calculator.Client/Layout/MainLayout.razor', import.meta.url), 'utf8');
    assert.match(layout, /<CalculatorSegmentedNav \/>\s*<div class="mini-route-content" @key="Current.Href">/);
    assert.match(css, /\.mini-route-content\s*\{[^}]*gex-page-reveal 320ms[^}]*backwards/);
    assert.match(css, /\.mini-route-content :is\([^}]*\.mini-surface[^}]*gex-section-reveal 380ms/);
    assert.match(css, /nth-child\(n\+5\)\s*\{ animation-duration: 400ms; animation-delay: 140ms;/);
    assert.match(css, /@media \(prefers-reduced-motion: reduce\)\s*\{\s*\.mini-route-content,[\s\S]*animation: none !important/);
    assert.doesNotMatch(css, /@keyframes mini-page-enter/);
});

test('Mini desktop invoice split uses one native surface and an upward tooltip', () => {
    const markup = readFileSync(new URL('../../src/Calculator/Client/GoldEx.Calculator.Client/Components/QuickInvoiceFloatingFab.razor', import.meta.url), 'utf8');
    const css = asset('css/quick-invoice-fab.css');
    assert.doesNotMatch(markup, /<MudButtonGroup|<MudTooltip/);
    assert.match(markup, /<button[^>]*class="qi-invoice-submit"[^>]*FinalizeInvoiceAsync/);
    assert.match(markup, /<button[^>]*class="qi-invoice-list"[^>]*OpenBasketDialogAsync/);
    assert.match(css, /\.qi-invoice-split button\s*\{[^}]*border-radius: 0;/);
    assert.match(css, /\.qi-invoice-tooltip\s*\{[^}]*inset-block-end: calc\(100% \+ 8px\)/);
});
