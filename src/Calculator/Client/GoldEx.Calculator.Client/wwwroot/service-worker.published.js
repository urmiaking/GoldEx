/// <reference no-default-lib="true" />
/// <reference lib="webworker" />

self.importScripts('./service-worker-assets.js');

const CACHE_PREFIX = 'goldex-calculator-static-v2-';
const isPlatformHost = () => true;

const BUILD_VERSION = self.assetsManifest.version;
const CACHE_NAME = CACHE_PREFIX + BUILD_VERSION;
const LEGACY_CACHE_PREFIX = 'blazor-cache-';
const COMPLETE = new URL('./__goldex-sw-complete__', self.registration.scope).href;
const MINI_SHELL = new URL('./__goldex-mini-public-shell__', self.registration.scope).href;
const MINI_SHELL_HEADER = 'X-GoldEx-Mini-Public-Shell';
// Server-side Blazor fingerprints (e.g. app.<hash>.css) are not included
// in the client's assets manifest. Only public CSS/scripts from the
// explicitly marked anonymous shell may supplement that manifest.
const MINI_PUBLIC_SHELL_ASSET = /^\/(?:\b(?:_content|_framework|css|js)\/[A-Za-z0-9_./-]+|(?:GoldEx\.Calculator\.Server(?:\.[A-Za-z0-9_-]+)?\.styles|quick-invoice(?:\.[A-Za-z0-9_-]+)?|sw-events(?:\.[A-Za-z0-9_-]+)?))\.(?:m?js|css)$/i;
const PRECACHE_INCLUDE = /\.(?:m?js|css|json|woff2?|png|jpe?g|gif|ico|svg|webp|wasm|dll|dat|blat)$/i;
const PRECACHE_EXCLUDE = /(?:^|\/)(?:service-worker(?:\.published|-assets)?\.js|GoldEx\.Calculator\.Client\.styles\.css)$/i;
const scopeUrl = new URL(self.registration.scope);
// The .NET 11 client manifest includes the standalone WASM loader even though
// neither hosted Blazor Web App publishes it; both boot via blazor.web.js.
const standaloneWasmBootstrap = new URL('./_framework/blazor.webassembly.js', scopeUrl).pathname;
const assets = new Map();
for (const asset of self.assetsManifest.assets) {
    const url = new URL(asset.url, scopeUrl);
    if (url.origin !== scopeUrl.origin || !url.pathname.startsWith(scopeUrl.pathname)
        || url.search || url.hash || !PRECACHE_INCLUDE.test(url.pathname)
        || url.pathname === standaloneWasmBootstrap || PRECACHE_EXCLUDE.test(url.pathname)
        || /^\/(?:api|account|uploads|health|_blazor)(?:\/|$)/i.test(url.pathname)) continue;
    assets.set(url.href, asset.hash);
}

let lastProgress;
const belongsToScope = client => {
    try {
        const url = new URL(client.url);
        return url.origin === scopeUrl.origin && url.pathname.startsWith(scopeUrl.pathname);
    } catch { return false; }
};

async function report(phase, completed, total) {
    lastProgress = { type: 'GOLDEX_PWA_PROGRESS', phase, completed, total, version: BUILD_VERSION };
    // A disappearing page must not fail the install.
    try {
        for (const client of await self.clients.matchAll({ type: 'window', includeUncontrolled: true })) {
            if (belongsToScope(client)) {
                try { client.postMessage(lastProgress); } catch {}
            }
        }
    } catch {}
}

const isPublicAssetResponse = response => response.ok && response.type === 'basic' && !response.redirected
    && !/\b(?:private|no-store)\b/i.test(response.headers.get('Cache-Control') || '')
    && !/text\/html/i.test(response.headers.get('Content-Type') || '');

async function getPublicShell() {
    const response = await fetch(new Request(scopeUrl, {
        cache: 'reload', credentials: 'omit', redirect: 'error', headers: { [MINI_SHELL_HEADER]: '1' }
    }));
    if (!response.ok || response.type !== 'basic' || response.redirected ||
        response.headers.get(MINI_SHELL_HEADER) !== '1' || !/text\/html/i.test(response.headers.get('Content-Type') || '')) {
        throw new Error('Anonymous Mini offline shell unavailable');
    }
    const html = await response.clone().text();
    const dynamicAssets = new Map();
    const knownIntegrity = new Map();
    const pathFor = value => {
        try {
            if (typeof value !== 'string' || /(?:^|\/)\.\.(?:\/|$)|%/i.test(value)) return undefined;
            const url = new URL(value, scopeUrl);
            return url.origin === scopeUrl.origin && url.pathname.startsWith(scopeUrl.pathname)
                && !url.search && !url.hash && MINI_PUBLIC_SHELL_ASSET.test(url.pathname)
                && url.pathname !== standaloneWasmBootstrap && !PRECACHE_EXCLUDE.test(url.pathname) ? url.href : undefined;
        } catch { return undefined; }
    };
    const add = (value, integrity = '') => {
        const url = typeof value === 'string' ? pathFor(value) : undefined;
        if (url && !assets.has(url)) {
            dynamicAssets.set(url, knownIntegrity.get(url) || /^sha(?:256|384|512)-/.test(integrity) && integrity || '');
        }
    };
    for (const match of html.matchAll(/<script\b[^>]*type=["']importmap["'][^>]*>([\s\S]*?)<\/script>/gi)) {
        const map = JSON.parse(match[1]);
        for (const [path, integrity] of Object.entries(map.integrity || {})) {
            const url = pathFor(path);
            if (url && typeof integrity === 'string' && /^sha(?:256|384|512)-/.test(integrity)) {
                knownIntegrity.set(url, integrity);
            }
        }
        for (const [key, value] of Object.entries(map.imports || {})) {
            const canonical = pathFor(value);
            const alias = pathFor(key);
            if (!canonical) continue;
            if (!knownIntegrity.has(canonical) && alias && assets.get(alias)) {
                knownIntegrity.set(canonical, assets.get(alias));
            }
            add(canonical);
        }
    }
    for (const entry of html.matchAll(/<(script|link)\b([^>]+)>/gi)) {
        const attrs = Object.fromEntries([...entry[2].matchAll(/\b([a-z][a-z0-9-]*)\s*=\s*["']([^"']*)["']/gi)]
            .map(match => [match[1].toLowerCase(), match[2]]));
        if (entry[1].toLowerCase() === 'script' && attrs.src) add(attrs.src, attrs.integrity);
        if (entry[1].toLowerCase() === 'link' && attrs.href
            && /(?:^|\s)(?:stylesheet|modulepreload)(?:\s|$)/i.test(attrs.rel || '')) {
            add(attrs.href, attrs.integrity);
        }
    }
    return { response, dynamicAssets };
}

self.addEventListener('install', event => event.waitUntil((async () => {
    if (!isPlatformHost()) return;
    let total = assets.size + 1;
    let completed = 0;
    let writable = false;
    await report('downloading', completed, total);
    try {
        const cache = await caches.open(CACHE_NAME);
        // A worker-only update can use the same asset manifest as the active
        // worker. A fully staged cache is immutable; never delete or rewrite it.
        if (!(await cache.match(COMPLETE))) {
            writable = true;
            const shell = await getPublicShell();
            const entries = [...assets];
            entries.push(...shell.dynamicAssets);
            total = entries.length + 1;
            for (let index = 0; index < entries.length; index += 8) {
                const results = await Promise.allSettled(entries.slice(index, index + 8).map(async ([url, integrity]) => {
                    const request = new Request(url, {
                        cache: 'reload', credentials: 'omit', redirect: 'error', integrity
                    });
                    const response = await fetch(request);
                    if (!isPublicAssetResponse(response)) throw new Error('Offline asset unavailable: ' + url);
                    await cache.put(url, response);
                    completed++;
                }));
                const failure = results.find(result => result.status === 'rejected');
                if (failure) throw failure.reason;
                await report('downloading', completed, total);
            }
            await cache.put(MINI_SHELL, shell.response);
            await cache.put(COMPLETE, new Response('1'));
        }
        await report('ready', total, total);
    } catch (error) {
        if (writable) await caches.delete(CACHE_NAME);
        await report('error', completed, total);
        throw error;
    }
})()));

self.addEventListener('activate', event => event.waitUntil((async () => {
    const keys = await caches.keys();
    await Promise.all(keys
        .filter(name => (name.startsWith(CACHE_PREFIX) || name.startsWith(LEGACY_CACHE_PREFIX)) &&
            (!isPlatformHost() || name !== CACHE_NAME))
        .map(name => caches.delete(name)));
    if (!isPlatformHost()) {
        await self.registration.unregister();
        return;
    }
    await self.clients.claim();
})()));

self.addEventListener('message', event => {
    if (!belongsToScope(event.source)) return;
    if (event.data?.type === 'GOLDEX_PWA_STATUS' && lastProgress) event.source.postMessage(lastProgress);
    if (event.data?.type === 'GOLDEX_PWA_ACTIVATE' || event.data?.action === 'skipWaiting') {
        event.waitUntil(self.skipWaiting());
    }
});

self.addEventListener('fetch', event => {
    const request = event.request;
    if (request.method !== 'GET' || !isPlatformHost()) return;
    const url = new URL(request.url);
    if (url.origin !== scopeUrl.origin || !url.pathname.startsWith(scopeUrl.pathname)
        || /^\/(?:api|account|uploads|health|_blazor)(?:\/|$)/i.test(url.pathname)) return;

    if (request.mode === 'navigate' || request.headers.get('accept')?.includes('text/html')
        || request.headers.has('blazor-enhanced-nav')) {
        // SSR responses may contain account, store or authentication data.
        // Never persist them; show a generic offline notice on network failure.
        event.respondWith(fetch(request).catch(async () => {
            const route = url.pathname.toLowerCase().replace(/\/$/, '') || '/';
            if (request.mode === 'navigate' && !url.search && (route === '/' || route === '/simple')) {
                const safeShell = await (await caches.open(CACHE_NAME)).match(MINI_SHELL);
                if (safeShell) return safeShell;
            }
            return new Response(
            '<!DOCTYPE html><html lang="fa" dir="rtl"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>خطای ارتباط با سرور</title><style>body{font-family:system-ui,-apple-system,sans-serif;display:flex;align-items:center;justify-content:center;height:100vh;margin:0;background:#18181b;color:#f4f4f5;text-align:center;padding:20px}h1{font-size:1.4rem;color:#daa520;margin-bottom:8px}p{color:#a1a1aa;margin-bottom:20px;font-size:0.95rem}button{background:#daa520;border:none;color:#000;font-weight:bold;padding:10px 24px;border-radius:8px;cursor:pointer;font-size:14px}</style></head><body><div><h1>عدم برقراری ارتباط با سرور</h1><p>لطفاً اتصال اینترنت خود را بررسی نمایید.</p><button onclick="location.reload()">تلاش مجدد</button></div></body></html>',
            { status: 503, headers: { 'Content-Type': 'text/html; charset=utf-8', 'Cache-Control': 'no-store' } }
            );
        }));
        return;
    }

    if ((!assets.has(url.href) && (url.search || !MINI_PUBLIC_SHELL_ASSET.test(url.pathname)))
        || request.headers.has('range')) return;
    // Read only the active build's cache, never the installing or waiting build.
    event.respondWith((async () => {
        const cache = await caches.open(CACHE_NAME);
        return await cache.match(url.href, { ignoreVary: true }) || fetch(request);
    })());
});
