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
