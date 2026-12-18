/// <reference no-default-lib="true" />
/// <reference lib="webworker" />

self.importScripts('./service-worker-assets.js');
self.importScripts('/notification-worker.js');

const CACHE_PREFIX = 'goldex-enterprise-static-v2-';
const isPlatformHost = () => {
    const host = self.location.hostname.toLowerCase();
    return host === 'localhost' || host === '127.0.0.1' || host === 'goldexsoft.ir' || host.endsWith('.goldexsoft.ir');
};

const BUILD_VERSION = self.assetsManifest.version;
const CACHE_NAME = CACHE_PREFIX + BUILD_VERSION;
const LEGACY_CACHE_PREFIX = 'blazor-cache-';
const COMPLETE = new URL('./__goldex-sw-complete__', self.registration.scope).href;
const ACTIVE = new URL('./__goldex-sw-active__', self.registration.scope).href;
const PRECACHE_INCLUDE = /\.(?:m?js|css|json|woff2?|png|jpe?g|gif|ico|svg|webp|wasm|dll|dat|blat)$/i;
const PRECACHE_EXCLUDE = /(?:^|\/)(?:service-worker(?:\.published|-assets)?\.js|GoldEx\.Client\.styles\.css)$/i;
const scopeUrl = new URL(self.registration.scope);
// The .NET 11 client manifest includes the standalone WASM loader even though
// neither hosted Blazor Web App publishes it; both boot via blazor.web.js.
const standaloneWasmBootstrap = new URL('./_framework/blazor.webassembly.js', scopeUrl).pathname;
const isPublicStorefrontAsset = path => /^(?:\/assets\/(?:vitrine|fontawesome)|\/uploads)(?:\/|$)/i.test(path);
const assets = new Map();
for (const asset of self.assetsManifest.assets) {
    const url = new URL(asset.url, scopeUrl);
    if (url.origin !== scopeUrl.origin || !url.pathname.startsWith(scopeUrl.pathname)
        || url.search || url.hash || !PRECACHE_INCLUDE.test(url.pathname)
        || url.pathname === standaloneWasmBootstrap || PRECACHE_EXCLUDE.test(url.pathname) || isPublicStorefrontAsset(url.pathname)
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
    && !/\bprivate\b/i.test(response.headers.get('Cache-Control') || '')
    && !/text\/html/i.test(response.headers.get('Content-Type') || '');

self.addEventListener('install', event => event.waitUntil((async () => {
    if (!isPlatformHost()) return;
    const total = assets.size;
    let completed = 0;
    let writable = false;
    await report('downloading', completed, total);
    try {
        const cache = await caches.open(CACHE_NAME);
        // A worker-only update can use the same asset manifest as the active
        // worker. A fully staged cache is immutable; never delete or rewrite it.
        if (!(await cache.match(COMPLETE))) {
            writable = true;
            const entries = [...assets];
            for (let index = 0; index < entries.length; index += 8) {
                const results = await Promise.allSettled(entries.slice(index, index + 8).map(async ([url, integrity]) => {
                    const request = new Request(url, {
                        cache: 'reload', credentials: 'omit', redirect: 'error', integrity
                    });
                    const response = await fetch(request);
                    if (!isPublicAssetResponse(response)) throw new Error('Offline asset unavailable: ' + url);
                    if (/\bno-store\b/i.test(response.headers.get('Cache-Control') || '')) {
                        // Validate the full download, but leave revalidation-only assets out of CacheStorage.
                        await response.arrayBuffer();
                    } else {
                        await cache.put(url, response);
                    }
                    completed++;
                }));
                const failure = results.find(result => result.status === 'rejected');
                if (failure) throw failure.reason;
                await report('downloading', completed, total);
            }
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
    try {
        // Write only when genuinely active; an installing cache is not proof
        // of a prior generation with the page-level unsaved-edit protection.
        await (await caches.open(CACHE_NAME)).put(ACTIVE, new Response('1'));
    } catch { /* Later activation checks will conservatively probe. */ }
})()));

// On the first transition, an old page can reload unconditionally when the
// controller changes. WindowClient.url identifies the creation URL in Chrome,
// not the current SPA route: a window opened on the dashboard might be
// editing an invoice now. Any in-scope window must confirm its new page guard
// before we supersede the old generation. Normal v2 upgrades skip this probe.
const legacyProbeTimeout = 650;
const legacyGuardInterval = 1000;
const legacyGuardDuration = 12000;
let activationAttempt;
let explicitlyLegacy = false;
const activationRequesters = new Map();
const informedRequesters = new Set();

function queryUpdateGuard(client) {
    return new Promise(resolve => {
        try {
            const { port1, port2 } = new MessageChannel();
            const finish = value => {
                clearTimeout(timeout);
                port1.close();
                resolve(value);
            };
            const timeout = setTimeout(() => finish(false), legacyProbeTimeout);
            port1.onmessage = event => finish(event.data?.type === 'GOLDEX_PWA_GUARD_READY');
            port1.onmessageerror = () => finish(false);
            try {
                client.postMessage({ type: 'GOLDEX_PWA_GUARD_QUERY' }, [port2]);
            } catch {
                port2.close();
                finish(false);
            }
        } catch {
            resolve(false);
        }
    });
}

async function hasPossibleLegacyWindow() {
    try {
        const current = await self.clients.matchAll({ type: 'window', includeUncontrolled: true });
        const results = await Promise.all(current.filter(belongsToScope).map(queryUpdateGuard));
        return results.some(acknowledged => !acknowledged);
    } catch {
        return true;
    }
}

async function runActivationGuard() {
    let established = false;
    try {
        const names = await caches.keys();
        if (!names.some(name => name.startsWith(LEGACY_CACHE_PREFIX))) {
            for (const cacheName of names.filter(name => name.startsWith(CACHE_PREFIX))) {
                if (await caches.match(ACTIVE, { cacheName })) {
                    established = true;
                    break;
                }
            }
        }
    } catch { /* Absent or unknown evidence never proves a protected active generation. */ }
    if (established && !explicitlyLegacy) {
        await self.skipWaiting();
        return;
    }
    const deadline = Date.now() + legacyGuardDuration;
    while (Date.now() < deadline) {
        if (!(await hasPossibleLegacyWindow())) {
            await self.skipWaiting();
            return;
        }
        for (const [identity, requester] of activationRequesters) {
            if (informedRequesters.has(identity)) continue;
            informedRequesters.add(identity);
            try { requester.postMessage({ type: 'GOLDEX_PWA_LEGACY_CLIENT_OPEN' }); } catch {}
        }
        const remainder = deadline - Date.now();
        if (remainder <= 0) return;
        await new Promise(resolve => setTimeout(resolve, Math.min(legacyGuardInterval, remainder)));
    }
}

function requestActivation(source, legacy) {
    explicitlyLegacy ||= legacy;
    activationRequesters.set(source.id || source, source);
    if (!activationAttempt) {
        activationAttempt = runActivationGuard().finally(() => {
            explicitlyLegacy = false;
            activationRequesters.clear();
            informedRequesters.clear();
            activationAttempt = undefined;
        });
    }
    return activationAttempt;
}

self.addEventListener('message', event => {
    if (!belongsToScope(event.source)) return;
    if (event.data?.type === 'GOLDEX_PWA_STATUS' && lastProgress) event.source.postMessage(lastProgress);
    const legacy = event.data?.action === 'skipWaiting';
    if (event.data?.type === 'GOLDEX_PWA_ACTIVATE' || legacy) {
        event.waitUntil(requestActivation(event.source, legacy));
    }
});

self.addEventListener('fetch', event => {
    const request = event.request;
    if (request.method !== 'GET' || !isPlatformHost()) return;
    const url = new URL(request.url);
    if (url.origin !== scopeUrl.origin || !url.pathname.startsWith(scopeUrl.pathname)
        || /^\/(?:api|account|uploads|health|_blazor)(?:\/|$)/i.test(url.pathname)) return;
    /* ============================
     * 0. D. BYPASS FOR VITRINE ROUTES & MEDIA ON PLATFORM HOSTS
     *    Never intercept Vitrine routes, Vitrine assets, range or video requests.
     *    Returning early without calling event.respondWith allows direct browser network handling.
     * ============================ */
    const isRangeRequest = event.request.headers.has('range');
    const isVideoRequest =
        event.request.destination === 'video' ||
        /\.mp4$|\.webm$|\.ogg$|\.mov$|\.m4v$/i.test(url.pathname);
    const isVitrineAsset =
        url.pathname.includes('/assets/vitrine/') ||
        url.pathname.includes('/assets/fontawesome/') ||
        url.pathname.startsWith('/uploads/products/') ||
        url.pathname.startsWith('/api/vitrine/') ||
        url.pathname.startsWith('/api/v1/vitrine/');

    const isVitrineNavigation = (event.request.mode === 'navigate') && (() => {

        const segments = url.pathname.split('/').filter(Boolean);
        if (segments.length === 0) return false;
        if (segments.length > 3) return false;

        const firstSegment = segments[0].toLowerCase();
        const reserved = [
            'account', 'dashboard', 'invoices', 'products', 'finances', 'base-info',
            'settings', 'quick-invoice', 'user-accounts', 'blogs', 'reporting',
            'customers', 'inventory-stocks', 'calculator', 'price-board', 'product-categories',
            'transactions', 'register-product', 'api', '_content', '_framework', '_blazor',
            'nostore', 'not-found', 'under-development', 'error', 'swagger', 'healthcheck', 'serilog-ui', 'ssr'
        ];
        if (reserved.includes(firstSegment)) return false;

        // Custom domain routes without slug:
        if (['catalog', 'about'].includes(firstSegment)) return true;
        if (firstSegment === 'p' && segments.length === 2) return true;

        // Shape check with slug:
        // 1. /{slug}
        if (segments.length === 1) return true;
        // 2. /{slug}/catalog or /{slug}/about
        if (segments.length === 2 && ['catalog', 'about'].includes(segments[1].toLowerCase())) return true;
        // 3. /{slug}/p/{barcode}
        if (segments.length === 3 && segments[1].toLowerCase() === 'p') return true;

        return false;
    })();

    if (isRangeRequest || isVideoRequest || isVitrineAsset || isVitrineNavigation) {
        return;
    }

    if (request.mode === 'navigate' || request.headers.get('accept')?.includes('text/html')
        || request.headers.has('blazor-enhanced-nav')) {
        // SSR responses may contain account, store or authentication data.
        // Never persist them; show a generic offline notice on network failure.
        event.respondWith(fetch(request).catch(() => new Response(
            '<!DOCTYPE html><html lang="fa" dir="rtl"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>خطای ارتباط با سرور</title><style>body{font-family:system-ui,-apple-system,sans-serif;display:flex;align-items:center;justify-content:center;height:100vh;margin:0;background:#18181b;color:#f4f4f5;text-align:center;padding:20px}h1{font-size:1.4rem;color:#daa520;margin-bottom:8px}p{color:#a1a1aa;margin-bottom:20px;font-size:0.95rem}button{background:#daa520;border:none;color:#000;font-weight:bold;padding:10px 24px;border-radius:8px;cursor:pointer;font-size:14px}</style></head><body><div><h1>عدم برقراری ارتباط با سرور</h1><p>لطفاً اتصال اینترنت خود را بررسی نمایید.</p><button onclick="location.reload()">تلاش مجدد</button></div></body></html>',
            { status: 503, headers: { 'Content-Type': 'text/html; charset=utf-8', 'Cache-Control': 'no-store' } }
        )));
        return;
    }

    if (!assets.has(url.href) || request.headers.has('range')) return;
    // Read only the active build's cache, never the installing or waiting build.
    event.respondWith((async () => {
        const cache = await caches.open(CACHE_NAME);
        return await cache.match(url.href, { ignoreVary: true }) || fetch(request);
    })());
});
