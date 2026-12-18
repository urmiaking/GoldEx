import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';
import test from 'node:test';
import vm from 'node:vm';
import { MessageChannel } from 'node:worker_threads';

const origin = 'https://localhost:8443';
const workers = [
    ['Enterprise', 'goldex-enterprise-static-v2-', '../../src/App/Client/GoldEx.Client/wwwroot/service-worker.published.js'],
    ['Calculator', 'goldex-calculator-static-v2-', '../../src/Calculator/Client/GoldEx.Calculator.Client/wwwroot/service-worker.published.js']
];

async function harness(file, manifest, existing = {}, shellHtml = '<main>Anonymous Mini</main>') {
    const cacheMap = new Map(Object.entries(existing));
    const seen = [];
    const messages = [];
    const handlers = {};
    let claimed = 0;
    let activations = 0;
    let online = async () => ({ ok: true, type: 'basic', redirected: false,
        headers: new Headers({ 'content-type': 'application/javascript' }) });
    const mini = file.includes('/Calculator/');
    const shellResponse = new Response(shellHtml, {
        headers: { 'content-type': 'text/html', 'X-GoldEx-Mini-Public-Shell': '1' }
    });
    Object.defineProperty(shellResponse, 'type', { value: 'basic' });
    const client = { id: 'requester', url: origin + '/invoices', postMessage: (message, ports) => {
        messages.push(message);
        if (message.type === 'GOLDEX_PWA_GUARD_QUERY') {
            ports[0].postMessage({ type: 'GOLDEX_PWA_GUARD_READY' });
            ports[0].close();
        }
    } };
    const crossOrigin = { url: 'https://not-local.test/invoices/create', postMessage: () => assert.fail('cross origin message') };
    let clients = [client, crossOrigin];
    const caches = {
        keys: async () => [...cacheMap.keys()],
        match: async (key, { cacheName }) => cacheMap.get(cacheName)?.get(key),
        open: async name => {
            if (!cacheMap.has(name)) cacheMap.set(name, new Map());
            const data = cacheMap.get(name);
            return { match: async key => data.get(key), put: async (key, val) => { data.set(key, val); } };
        },
        delete: async name => cacheMap.delete(name)
    };
    const self = {
        assetsManifest: { version: 'next', assets: manifest },
        location: new URL(origin),
        registration: { scope: origin + '/' },
        clients: { matchAll: async () => clients,
            claim: async () => { claimed++; } },
        skipWaiting: async () => { activations++; },
        importScripts() {},
        addEventListener: (name, cb) => { handlers[name] = cb; }
    };
    vm.runInNewContext(await readFile(new URL(file, import.meta.url), 'utf8'), {
        self, caches, URL, Request, Response, MessageChannel, clearTimeout,
        setTimeout: (cb, ms) => setTimeout(cb, Math.max(1, Math.floor(ms / 12))),
        Date: { now: () => Date.now() * 12 },
        fetch: async request => { seen.push(request); return mini && request.url === origin + '/' && request.headers.get('X-GoldEx-Mini-Public-Shell') === '1'
            ? shellResponse : online(request); }
    });
    function emit(name, event = {}) {
        let result;
        handlers[name]({ waitUntil: promise => { result = promise; }, respondWith: promise => { result = promise; }, ...event });
        return result;
    }
    return { cacheMap, seen, messages, emit, client, setFetch: value => { online = value; },
        setClients: values => { clients = [client, crossOrigin, ...values]; },
        activations: () => activations, claimed: () => claimed };
}

const bundledAsset = { url: '_framework/app.hash.js', hash: 'sha256-abc' };
for (const [name, prefix, file] of workers) {
    test(name + ': install stages integrity-checked assets and remains waiting until activated', async () => {
        const oldName = prefix + 'old';
        const h = await harness(file, [bundledAsset, { url: 'https://not-local.test/a.js' },
            { url: 'api/private.json' }, { url: 'service-worker.js' }], { [oldName]: new Map(), 'blazor-cache-old-api': new Map(), unrelated: new Map() });
        await h.emit('install');
        assert.equal(h.seen.length, name === 'Calculator' ? 2 : 1);
        assert.equal(h.seen.every(request => request.credentials === 'omit'), true);
        assert.equal(h.seen.at(-1).integrity, 'sha256-abc');
        assert.equal(h.messages[0].phase, 'downloading');
        assert.equal(h.messages[0].completed, 0);
        assert.equal(h.messages.at(-1).phase, 'ready');
        assert.equal(h.messages.at(-1).completed, name === 'Calculator' ? 2 : 1);
        assert.equal(h.activations(), 0);
        assert.equal(h.cacheMap.has(oldName), true);
        await h.emit('message', { source: h.client, data: { type: 'GOLDEX_PWA_ACTIVATE' } });
        await h.emit('activate');
        assert.equal(h.activations(), 1);
        assert.equal(h.claimed(), 1);
        assert.deepEqual([...h.cacheMap.keys()], ['unrelated', prefix + 'next']);
        const networkCalls = h.seen.length;
        const cached = await h.emit('fetch', { request: new Request(origin + '/' + bundledAsset.url) });
        assert.equal(cached.ok, true);
        assert.equal(h.seen.length, networkCalls);
        assert.equal(h.emit('fetch', { request: new Request(origin + '/api/private.json') }), undefined);
        assert.equal(h.emit('fetch', { request: new Request(origin + '/Account/Login') }), undefined);
    });

    test(name + ': failed install discards only the unfinished build and never reports ready', async () => {
        const oldName = prefix + 'old';
        const h = await harness(file, [bundledAsset], { [oldName]: new Map() });
        h.setFetch(async () => ({ ok: true, redirected: false, type: 'basic',
            headers: new Headers({ 'content-type': 'text/html' }) }));
        await assert.rejects(h.emit('install'), /Offline asset unavailable/);
        assert.equal(h.messages.at(-1).phase, 'error');
        assert.equal(h.messages.some(message => message.phase === 'ready'), false);
        assert.deepEqual([...h.cacheMap.keys()], [oldName]);
        assert.equal(h.activations(), 0);
    });

    test(name + ': .NET 11 hosted worker ignores only the absent standalone WebAssembly bootstrap', async () => {
        const standalone = { url: '_framework/blazor.webassembly.js', hash: 'sha256-8m04B5bRZyZ/uufVgrxlxCtMir2neTrXaQv/2H5QXrY=' };
        const hosted = { url: '_framework/blazor.web.js', hash: 'sha256-hosted-bootstrap' };
        const required = { url: '_framework/dotnet.native.hash.wasm', hash: 'sha256-required-runtime' };
        const legacyName = prefix + 'previous';
        const create = () => harness(file, [standalone, hosted, required], { [legacyName]: new Map() });
        const publicResponse = () => {
            const asset = new Response('known local asset', { headers: { 'content-type': 'application/javascript' } });
            Object.defineProperty(asset, 'type', { value: 'basic' });
            return asset;
        };
        const install = await create();
        install.setFetch(async request => {
            if (request.url.endsWith(standalone.url)) throw new TypeError('Fetch API cannot load the nonexistent logical file; SRI fails');
            return publicResponse();
        });
        await install.emit('install');
        assert.equal(install.seen.some(request => request.url.endsWith(standalone.url)), false);
        for (const asset of [hosted, required]) {
            assert.equal(install.seen.find(request => request.url.endsWith(asset.url)).integrity, asset.hash);
        }
        assert.equal(install.messages.at(-1).phase, 'ready');
        assert.equal(install.cacheMap.has(legacyName), true);
        const fail = await create();
        fail.setFetch(async request => {
            if (request.url.endsWith(required.url)) throw new TypeError('Required runtime SRI mismatch');
            return publicResponse();
        });
        await assert.rejects(fail.emit('install'), /Required runtime SRI mismatch/);
        assert.deepEqual([...fail.cacheMap.keys()], [legacyName]);
        assert.equal(fail.messages.at(-1).phase, 'error');
        assert.equal(fail.activations(), 0);
    });

    test(name + ': same-manifest worker update respects an already-complete cache', async () => {
        const h = await harness(file, [bundledAsset], { [prefix + 'next']: new Map([
            [origin + '/__goldex-sw-complete__', new Response('1')]
        ]) });
        await h.emit('install');
        assert.equal(h.seen.length, 0);
        assert.equal(h.messages.at(-1).phase, 'ready');
        const count = h.messages.length;
        h.emit('message', { source: h.client, data: { type: 'GOLDEX_PWA_STATUS' } });
        assert.equal(h.messages.length, count + 1);
    });

    test(name + ': offline navigation does not serve a previously cached authenticated shell', async () => {
        const h = await harness(file, [], { [prefix + 'next']: new Map([['/', new Response('user-specific data')]]) });
        h.setFetch(async () => { throw new Error('offline'); });
        const response = await h.emit('fetch', { request: { url: origin + '/invoices', method: 'GET', mode: 'navigate', headers: new Headers() } });
        assert.equal(response.status, 503);
        assert.equal(response.headers.get('cache-control'), 'no-store');
        assert.doesNotMatch(await response.text(), /user-specific data/);
    });
}

test('Mini cold-start serves only its staged anonymous root on approved tool routes', async () => {
    const [, , file] = workers[1];
    const h = await harness(file, [bundledAsset]);
    await h.emit('install');
    h.setFetch(async () => { throw new Error('offline'); });
    const navigate = path => h.emit('fetch', { request: {
        url: origin + path, method: 'GET', mode: 'navigate', headers: new Headers()
    } });
    const response = await navigate('/simple');
    assert.equal(response.status, 200);
    assert.match(await response.text(), /Anonymous Mini/);
    const privateResponse = await navigate('/invoices');
    assert.equal(privateResponse.status, 503);
});

test('Enterprise validates a no-store asset without retaining it or precaching showcase media', async () => {
    const [, prefix, file] = workers[0];
    const h = await harness(file, [bundledAsset, { url: 'assets/vitrine/storefront.js' }]);
    const publicResponse = new Response('public code', {
        headers: { 'content-type': 'application/javascript', 'cache-control': 'no-cache, no-store' }
    });
    Object.defineProperty(publicResponse, 'type', { value: 'basic' });
    h.setFetch(async () => publicResponse);
    await h.emit('install');
    assert.equal(h.seen.length, 1);
    assert.equal(h.cacheMap.get(prefix + 'next').has(origin + '/' + bundledAsset.url), false);
    assert.equal(h.messages.at(-1).phase, 'ready');
});

test('Mini stages only the signed anonymous shell’s public supplementary files including fingerprinted import aliases', async () => {
    const [, prefix, file] = workers[1];
    const alias = '_content/Shared/pwa.js';
    const mapped = '_content/Shared/pwa.hash.js';
    const boot = '_framework/blazor.web.js';
    const style = 'css/app.hash.css';
    const module = '_framework/extra.hash.js';
    const shell = `
        <link rel="stylesheet" href="/${style}">
        <link rel="modulepreload" href="/${module}">
        <link rel="icon" href="/missing.png">
        <script src="/${boot}"></script>
        <script src="/_framework/../api/private.js"></script>
        <script src="https://outside.test/external.js"></script>
        <script type="importmap">{"imports":{"./${alias}":"./${mapped}"},"integrity":{"./${mapped}":"sha256-target"}}</script>
    `;
    const h = await harness(file, [{ url: alias, hash: 'sha256-alias' }], {}, shell);
    await h.emit('install');
    const staged = h.seen.map(request => new URL(request.url).pathname);
    assert.deepEqual(staged.sort(), ['/', ...[alias, mapped, boot, style, module].map(path => '/' + path)].sort());
    assert.equal(h.seen.find(request => request.url.endsWith(mapped)).integrity, 'sha256-target');
    const networkCount = h.seen.length;
    assert.equal((await h.emit('fetch', { request: new Request(origin + '/' + style) })).ok, true);
    assert.equal(h.seen.length, networkCount);
    assert.equal(h.cacheMap.get(prefix + 'next').has(origin + '/missing.png'), false);
});

test('Enterprise first legacy migration leaves old invoice untouched, including concurrent modern requests', async () => {
    const [, , file] = workers[0];
    const h = await harness(file, [], { 'blazor-cache-old-api': new Map() });
    const oldInvoice = { id: 'old-editor', url: origin + '/INVOICES//Create///?invoiceType=Sell', postMessage: (_, ports) => ports[0].close() };
    h.setClients([oldInvoice]);
    const oldRequest = h.emit('message', { source: h.client, data: { action: 'skipWaiting' } });
    const newRequest = h.emit('message', { source: h.client, data: { type: 'GOLDEX_PWA_ACTIVATE' } });
    assert.equal(oldRequest, newRequest);
    await newRequest;
    assert.equal(h.activations(), 0);
    const blocked = h.messages.filter(message => message.type === 'GOLDEX_PWA_LEGACY_CLIENT_OPEN');
    assert.equal(blocked.length, 1);
    assert.deepEqual(Object.keys(blocked[0]), ['type']);
});

test('Enterprise retries the first migration when the legacy window closes during the bounded wait', async () => {
    const [, , file] = workers[0];
    const h = await harness(file, []);
    let queries = 0;
    const oldInvoice = { id: 'old-editor', url: origin + '/invoices/set/9ea3cbfd-b01e-4ff9-a136-87e5ef057f2c',
        postMessage: (_, ports) => {
            queries++;
            setTimeout(() => h.setClients([]), 15);
            ports[0].close();
        } };
    h.setClients([oldInvoice]);
    await h.emit('message', { source: h.client, data: { action: 'skipWaiting' } });
    assert.equal(queries, 1);
    assert.equal(h.activations(), 1);
});

test('Enterprise first migration may activate for a known modern invoice with its local guard', async () => {
    const [, , file] = workers[0];
    const h = await harness(file, [], { 'blazor-cache-old-api': new Map() });
    let queries = 0;
    const currentInvoice = { id: 'new-editor', url: origin + '/invoices/set?invoiceType=Purchase',
        postMessage: (message, ports) => {
            assert.equal(message.type, 'GOLDEX_PWA_GUARD_QUERY');
            queries++;
            ports[0].postMessage({ type: 'GOLDEX_PWA_GUARD_READY' });
            ports[0].close();
        } };
    h.setClients([currentInvoice]);
    await h.emit('message', { source: h.client, data: { type: 'GOLDEX_PWA_ACTIVATE' } });
    assert.equal(queries, 1);
    assert.equal(h.activations(), 1);
});

test('Enterprise first migration checks legacy dashboard creation URL despite unknown current SPA route', async () => {
    const [, , file] = workers[0];
    const h = await harness(file, []);
    h.client.url = origin + '/dashboard';
    let queried = false;
    h.client.postMessage = (message, ports) => {
        if (message.type === 'GOLDEX_PWA_GUARD_QUERY') {
            queried = true;
            ports[0].close();
        }
    };
    await h.emit('message', { source: h.client, data: { action: 'skipWaiting' } });
    assert(queried);
    assert.equal(h.activations(), 0);
});

test('Enterprise first migration ignores window clients of other origins', async () => {
    const [, , file] = workers[0];
    const h = await harness(file, []);
    await h.emit('message', { source: h.client, data: { action: 'skipWaiting' } });
    assert.equal(h.activations(), 1);
});

test('Enterprise modern-only generation uses the existing page guard and does not query peers', async () => {
    const [, , file] = workers[0];
    const h = await harness(file, [], { 'goldex-enterprise-static-v2-old': new Map([[origin + '/__goldex-sw-active__', new Response('1')]]) });
    h.setClients([{ id: 'modern', url: origin + '/invoices/create', postMessage: () => assert.fail('modern-only generation queried') }]);
    await h.emit('message', { source: h.client, data: { type: 'GOLDEX_PWA_ACTIVATE' } });
    assert.equal(h.activations(), 1);
});

test('Enterprise unestablished generation remains conservative after legacy CacheStorage is cleared', async () => {
    const [, , file] = workers[0];
    const h = await harness(file, [], { 'goldex-enterprise-static-v2-next': new Map([[origin + '/__goldex-sw-complete__', new Response('1')]]) });
    let queried = false;
    h.setClients([{ id: 'unknown', url: origin + '/invoices/set/' , postMessage: (_, ports) => {
        queried = true;
        ports[0].close();
    } }]);
    await h.emit('message', { source: h.client, data: { type: 'GOLDEX_PWA_ACTIVATE' } });
    assert(queried);
    assert.equal(h.activations(), 0);
});
