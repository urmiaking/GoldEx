import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';
import test from 'node:test';
import vm from 'node:vm';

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
    const client = { url: origin + '/invoices', postMessage: message => messages.push(message) };
    const caches = {
        keys: async () => [...cacheMap.keys()],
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
        clients: { matchAll: async () => [client, { url: 'https://not-local.test/', postMessage: () => assert.fail('cross origin message') }],
            claim: async () => { claimed++; } },
        skipWaiting: async () => { activations++; },
        importScripts() {},
        addEventListener: (name, cb) => { handlers[name] = cb; }
    };
    vm.runInNewContext(await readFile(new URL(file, import.meta.url), 'utf8'), {
        self, caches, URL, Request, Response, fetch: async request => { seen.push(request); return mini && request.url === origin + '/' && request.headers.get('X-GoldEx-Mini-Public-Shell') === '1'
            ? shellResponse : online(request); }
    });
    function emit(name, event = {}) {
        let result;
        handlers[name]({ waitUntil: promise => { result = promise; }, respondWith: promise => { result = promise; }, ...event });
        return result;
    }
    return { cacheMap, seen, messages, emit, client, setFetch: value => { online = value; },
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
