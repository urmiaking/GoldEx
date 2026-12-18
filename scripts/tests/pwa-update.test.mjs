import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { test } from 'node:test';
import vm from 'node:vm';
function page({ dirty = false, firstInstall = false, waiting = true, pathname = '/', selectorMatch = () => null } = {}) {
    const helper = readFileSync(new URL('../../src/App/Client/GoldEx.Client.Components/wwwroot/js/pwa-update.js', import.meta.url), 'utf8');
    const handlers = new Map(), docHandlers = new Map(), winHandlers = new Map(), loadHandlers = [], messages = [], timers = new Map();
    const intervals = [], panels = [];
    let reloads = 0, timerId = 0, checks = 0, now = 1000000;
    const nextWorker = { state: 'installed', postMessage: message => messages.push(message), addEventListener: (name, handler) => handlers.set('worker-' + name, handler) };
    const registration = { waiting: waiting ? nextWorker : null, installing: null, addEventListener: (name, handler) => handlers.set(name, handler),
        update: async () => { checks++; } };
    const serviceWorker = { controller: firstInstall ? null : {}, addEventListener: (name, action) => handlers.set(name, action), register: async () => registration };
    const document = { visibilityState: 'visible', readyState: 'loading', baseURI: 'https://example.test/', addEventListener: (name, action) => docHandlers.set(name, action), querySelector: selector => dirty ? {} : selectorMatch(selector),
        getElementById: () => null, body: { append(panel) { panels.push(panel); } },
        createElement: tag => ({ tag, children: [], textContent: '', setAttribute() {}, removeAttribute(name) { delete this[name]; }, append(...children) { this.children.push(...children); }, remove() { this.removed = true; } }) };
    const context = { URL, document, navigator: { userAgent: 'test', serviceWorker },
        window: { location: { pathname }, addEventListener: (name, action) => { if (name === 'load') loadHandlers.push(action); else winHandlers.set(name, action); } },
        location: { reload: () => reloads++ }, sessionStorage: { getItem: () => null, setItem() {} },
        matchMedia: () => ({ matches: false }), Date: { now: () => now },
        setTimeout: callback => { const id = ++timerId; timers.set(id, callback); return id; },
        clearTimeout: id => timers.delete(id), setInterval: callback => intervals.push(callback) };
    vm.runInNewContext(helper, context);
    return {
        messages, panels, registration, nextWorker, docHandlers, winHandlers, handlers,
        start: () => loadHandlers[0](),
        rerun: () => vm.runInNewContext(helper, context),
        get loadCount() { return loadHandlers.length; },
        setDirty: value => { dirty = value; },
        setPath: value => { context.window.location.pathname = value; },
        setVisibility: value => { document.visibilityState = value; },
        advance: ms => { now += ms; },
        claim: (worker, notify = true) => { serviceWorker.controller = worker; if (notify) handlers.get('controllerchange')(); },
        reconcile: () => intervals[1](),
        retry: () => { for (const [id, callback] of [...timers]) { timers.delete(id); callback(); } },
        poll: async () => { now += 300000; await intervals[0](); },
        get reloads() { return reloads; }, get checks() { return checks; }
    };
}
test('helper shows update feedback, activates automatically and reloads only once', async () => {
    const app = page();
    await app.start();
    assert.equal(app.messages.length, 1);
    assert.equal(app.messages[0].type, 'GOLDEX_PWA_ACTIVATE');
    assert.equal(app.panels.length, 1);
    assert.equal(app.panels[0].children[1].value, 100);
    assert.equal(app.reloads, 0);
    app.claim(app.nextWorker);
    app.claim(app.nextWorker);
    app.retry();
    assert.equal(app.reloads, 1);
});
test('helper defers activation and reload while an explicit critical workflow is active', async () => {
    const app = page({ dirty: true });
    await app.start();
    assert.equal(app.messages.length, 0);
    app.retry();
    assert.equal(app.messages.length, 0);
    app.setDirty(false);
    app.retry();
    assert.equal(app.messages.length, 1);
    app.setDirty(true);
    app.claim(app.nextWorker);
    assert.equal(app.reloads, 0);
    app.setDirty(false);
    app.retry();
    app.retry();
    assert.equal(app.reloads, 1);
});
test('helper protects opt-in financial forms and handles activation from another tab', async () => {
    const app = page({ waiting: false });
    await app.start();
    const form = { isConnected: true };
    app.docHandlers.get('input')({ target: { closest: () => form } });
    app.claim(app.nextWorker);
    app.retry();
    assert.equal(app.reloads, 0);
    form.isConnected = false;
    app.retry();
    app.retry();
    assert.equal(app.reloads, 1);
});
test('initial service worker claim does not reload; periodic checks discover later releases', async () => {
    const app = page({ firstInstall: true, waiting: false });
    await app.start();
    app.claim({});
    assert.equal(app.reloads, 0);
    app.registration.waiting = app.nextWorker;
    await app.poll();
    assert.equal(app.messages.length, 1);
    await app.poll();
    assert.equal(app.checks, 2);
    assert.equal(app.messages.length, 2); // The installed worker has not acknowledged activation.
    assert.ok(app.messages.every(x => x.type === 'GOLDEX_PWA_ACTIVATE'));
    app.claim(app.nextWorker);
    app.retry();
    assert.equal(app.reloads, 1);
});

test('installing update shows progress immediately, ignores other workers and keeps one panel', async () => {
    const app = page({ waiting: false });
    await app.start();
    app.nextWorker.state = 'installing';
    app.registration.installing = app.nextWorker;
    app.handlers.get('updatefound')();
    assert.equal(app.panels.length, 1);
    assert.equal(app.panels[0].children[1].value, undefined);
    const message = (source, completed) => app.handlers.get('message')({ source, data: { type: 'GOLDEX_PWA_PROGRESS', phase: 'downloading', completed, total: 4 } });
    message({}, 3);
    assert.equal(app.panels[0].children[1].value, undefined);
    message(app.nextWorker, 1);
    assert.equal(app.panels[0].children[1].value, 25);
    message(app.nextWorker, 3);
    message(app.nextWorker, 2);
    assert.equal(app.panels[0].children[1].value, 75);
    assert.equal(app.panels.length, 1);
    app.nextWorker.state = 'installed';
    app.handlers.get('worker-statechange')();
    assert.equal(app.panels[0].children[1].value, 100);
    assert.equal(app.messages.at(-1).type, 'GOLDEX_PWA_ACTIVATE');
});
test('first installation remains silent, failed update does not activate', async () => {
    const first = page({ waiting: false, firstInstall: true });
    await first.start();
    first.nextWorker.state = 'installing';
    first.registration.installing = first.nextWorker;
    first.handlers.get('updatefound')();
    assert.equal(first.panels.length, 0);
    const app = page({ waiting: false });
    await app.start();
    app.nextWorker.state = 'installing';
    app.registration.installing = app.nextWorker;
    app.handlers.get('updatefound')();
    app.nextWorker.state = 'redundant';
    app.handlers.get('worker-statechange')();
    assert.equal(app.messages.some(x => x.type === 'GOLDEX_PWA_ACTIVATE'), false);
    app.retry();
    assert.equal(app.panels[0].removed, true);
});
test('reconciles a missed installed event at 100 percent and a missed controllerchange', async () => {
    const app = page({ waiting: false });
    await app.start();
    app.nextWorker.state = 'installing';
    app.registration.installing = app.nextWorker;
    app.handlers.get('updatefound')();
    const message = () => app.handlers.get('message')({ source: app.nextWorker, data: { type: 'GOLDEX_PWA_PROGRESS', phase: 'downloading', completed: 4, total: 4 } });
    message();
    assert.equal(app.panels[0].children[1].value, 100);
    assert.match(app.panels[0].children[0].children[1].children[1].textContent, /آماده‌سازی/);
    app.nextWorker.state = 'installed';
    app.registration.installing = null;
    app.registration.waiting = app.nextWorker;
    app.reconcile();
    assert.equal(app.messages.at(-1).type, 'GOLDEX_PWA_ACTIVATE');
    const applying = app.panels[0].children[0].children[1].children[1].textContent;
    message();
    assert.equal(app.panels[0].children[0].children[1].children[1].textContent, applying);
    app.nextWorker.state = 'activated';
    app.registration.waiting = null;
    app.claim(app.nextWorker, false);
    app.reconcile();
    app.retry();
    app.reconcile();
    assert.equal(app.reloads, 1);
});
test('first controller claim ignores late progress and does not show an update or reload', async () => {
    const app = page({ firstInstall: true, waiting: false });
    await app.start();
    app.nextWorker.state = 'installing';
    app.registration.installing = app.nextWorker;
    app.handlers.get('updatefound')();
    app.nextWorker.state = 'activated';
    app.registration.installing = null;
    app.claim(app.nextWorker);
    app.handlers.get('message')({ source: app.nextWorker, data: { type: 'GOLDEX_PWA_PROGRESS', phase: 'downloading', completed: 4, total: 4 } });
    app.reconcile();
    assert.equal(app.panels.length, 0);
    assert.equal(app.reloads, 0);
});
test('activation by another tab during install cannot leave a stale download banner', async () => {
    const app = page({ waiting: false });
    await app.start();
    app.nextWorker.state = 'installing';
    app.registration.installing = app.nextWorker;
    app.handlers.get('updatefound')();
    app.nextWorker.state = 'activating';
    app.registration.installing = null;
    app.reconcile();
    assert.match(app.panels[0].children[0].children[1].children[1].textContent, /اعمال/);
    app.nextWorker.state = 'activated';
    app.claim(app.nextWorker);
    app.retry();
    assert.equal(app.reloads, 1);
});
test('enhanced navigation does not initialize a second update lifecycle', async () => {
    const app = page({ waiting: false });
    await app.start();
    const count = app.loadCount;
    app.rerun();
    assert.equal(app.loadCount, count);
});
test('an explicitly marked persistent draft clears only after an acknowledged save, not on submit', async () => {
    const app = page({ waiting: false });
    await app.start();
    let revision = '0';
    const form = { isConnected: true, getAttribute: () => revision };
    app.docHandlers.get('input')({ target: { closest: () => form } });
    app.registration.waiting = app.nextWorker;
    app.reconcile();
    assert.equal(app.messages.filter(x => x.type === 'GOLDEX_PWA_ACTIVATE').length, 0);
    // A failed or pending submit does not change the save revision.
    app.retry();
    assert.equal(app.messages.filter(x => x.type === 'GOLDEX_PWA_ACTIVATE').length, 0);
    revision = '1';
    app.setDirty(true);
    app.retry();
    assert.equal(app.messages.filter(x => x.type === 'GOLDEX_PWA_ACTIVATE').length, 0);
    app.setDirty(false);
    app.retry();
    assert.equal(app.messages.filter(x => x.type === 'GOLDEX_PWA_ACTIVATE').length, 1);
    // Edits after a successful save still block reload.
    app.docHandlers.get('change')({ target: { closest: () => form } });
    app.claim(app.nextWorker);
    app.retry();
    assert.equal(app.reloads, 0);
    revision = '2';
    app.retry();
    app.retry();
    assert.equal(app.reloads, 1);
});
test('activation watchdog retries only three times, then offers safe manual recovery', async () => {
    const app = page();
    await app.start();
    const sends = () => app.messages.filter(x => x.type === 'GOLDEX_PWA_ACTIVATE').length;
    assert.equal(sends(), 1);
    app.advance(4999); app.reconcile();
    assert.equal(sends(), 1);
    app.advance(1); app.reconcile();
    assert.equal(sends(), 2);
    app.advance(5000); app.reconcile();
    assert.equal(sends(), 3);
    app.advance(5000); app.reconcile();
    const button = app.panels[0].children[3];
    assert.equal(button.hidden, false);
    assert.equal(button.textContent, 'اعمال نسخه جدید');
    app.advance(60000); app.reconcile();
    assert.equal(sends(), 3);
    // A previously rendered manual action cannot bypass a newly dirty form.
    app.setDirty(true);
    button.onclick();
    assert.equal(sends(), 3);
    assert.equal(app.reloads, 0);
    app.setDirty(false);
    app.reconcile();
    button.onclick();
    assert.equal(sends(), 4);
    assert.equal(button.hidden, true);
    app.claim(app.nextWorker);
    app.retry();
    assert.equal(app.reloads, 1);
});

test('a waiting release superseded while a draft is open never reports failure for the replacement', async () => {
    const app = page({ waiting: false, dirty: true });
    const first = app.nextWorker;
    await app.start();
    app.setVisibility('hidden');
    first.state = 'installing';
    app.registration.installing = first;
    app.handlers.get('updatefound')();
    first.state = 'installed';
    app.registration.installing = null;
    app.registration.waiting = first;
    app.reconcile();
    const replacement = { state: 'installing', postMessage: m => app.messages.push(m), addEventListener() {} };
    first.state = 'redundant';
    app.registration.waiting = null;
    app.registration.installing = replacement;
    app.handlers.get('updatefound')();
    const phase = () => app.panels.at(-1).children[0].children[1].children[1].textContent;
    assert.doesNotMatch(phase(), /ناموفق/);
    assert.equal(app.reloads, 0);
    app.registration.installing = null;
    replacement.state = 'installed';
    app.registration.waiting = replacement;
    app.reconcile();
    assert.equal(app.messages.filter(m => m.type === 'GOLDEX_PWA_ACTIVATE').length, 0);
    app.setDirty(false);
    app.setVisibility('visible');
    app.docHandlers.get('visibilitychange')();
    assert.equal(app.messages.filter(m => m.type === 'GOLDEX_PWA_ACTIVATE').length, 1);
    app.claim(replacement);
    app.retry();
    assert.equal(app.reloads, 1);
});

test('dashboard presentation portal, informational modals and ordinary filter inputs do not delay reload', async () => {
    const openPortal = { role: 'presentation' };
    const app = page({ waiting: false, selectorMatch: s => /dialog|\bmud-form\b/.test(s) ? openPortal : null });
    await app.start();
    app.docHandlers.get('input')({ target: { closest: selector =>
        selector.includes('form') ? { isConnected: true } : null } });
    app.registration.waiting = app.nextWorker;
    app.reconcile();
    assert.equal(app.messages.filter(m => m.type === 'GOLDEX_PWA_ACTIVATE').length, 1);
    app.claim(app.nextWorker);
    app.retry();
    app.reconcile();
    assert.equal(app.reloads, 1);
});

test('only a real legacy create/edit invoice view matches the normalized route fallback', async () => {
    let editor = true;
    const app = page({ pathname: '/INVOICES//set/demo-id/', selectorMatch: s =>
        editor && s === '.invoice-workspace' ? {} : null });
    await app.start();
    assert.equal(app.messages.length, 0);
    app.setPath('/invoices/list');
    editor = false;
    app.retry();
    assert.equal(app.messages.filter(m => m.type === 'GOLDEX_PWA_ACTIVATE').length, 1);
    const notAuthorized = page({ pathname: '/invoices/create/' });
    await notAuthorized.start();
    assert.equal(notAuthorized.messages.filter(m => m.type === 'GOLDEX_PWA_ACTIVATE').length, 1);
});

test('safe background dashboard advances; a simultaneous invoice tab only reloads after finishing', async () => {
    const dashboard = page({ waiting: false }), invoice = page({ waiting: false, dirty: true });
    dashboard.setVisibility('hidden');
    await Promise.all([dashboard.start(), invoice.start()]);
    dashboard.registration.waiting = dashboard.nextWorker;
    invoice.registration.waiting = invoice.nextWorker;
    dashboard.reconcile(); invoice.reconcile();
    assert.equal(dashboard.messages.filter(m => m.type === 'GOLDEX_PWA_ACTIVATE').length, 1);
    assert.equal(invoice.messages.length, 0);
    dashboard.claim(dashboard.nextWorker); invoice.claim(invoice.nextWorker);
    dashboard.retry(); invoice.retry();
    assert.equal(dashboard.reloads, 1);
    assert.equal(invoice.reloads, 0);
    invoice.setDirty(false); invoice.retry(); invoice.retry();
    assert.equal(invoice.reloads, 1);
});

test('current invoice tab attests only to its own waiting candidate and keeps holding local edits', async () => {
    const app = page({ dirty: true });
    await app.start();
    const replies = [];
    const ports = [{ postMessage: m => replies.push(m.type) }];
    const ask = source => app.handlers.get('message')({ source, ports, data: { type: 'GOLDEX_PWA_GUARD_QUERY' } });
    ask({ state: 'installed' }); ask(app.nextWorker);
    assert.deepEqual(replies, ['GOLDEX_PWA_GUARD_READY']);
    app.claim(app.nextWorker);
    app.retry();
    assert.equal(app.reloads, 0);
});

test('confirmed first-migration legacy client is explained and safely rechecked', async () => {
    const app = page();
    await app.start();
    const sends = () => app.messages.filter(m => m.type === 'GOLDEX_PWA_ACTIVATE').length;
    app.handlers.get('message')({ source: app.nextWorker, data: { type: 'GOLDEX_PWA_LEGACY_CLIENT_OPEN' } });
    const detail = () => app.panels.at(-1).children[2].textContent;
    assert.match(detail(), /تب از نسخهٔ قبلی/);
    app.advance(10000); app.reconcile();
    assert.equal(sends(), 1);
    app.advance(20001); app.reconcile();
    assert.equal(sends(), 2);
    app.claim(app.nextWorker);
    app.retry();
    assert.equal(app.reloads, 1);
});
