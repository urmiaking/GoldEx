import { bind as bindPanel } from './side-panel.js';

export const bind = panel => bindPanel(panel, '[data-notification-close]');

const optOutKey = 'GoldEx.PushDisabled';
const bounded = promise => new Promise((resolve, reject) => {
    const timer = setTimeout(() => reject(new Error('Push service timed out.')), 20000);
    Promise.resolve(promise).then(value => { clearTimeout(timer); resolve(value); }, error => { clearTimeout(timer); reject(error); });
});
const supported = () => window.isSecureContext && 'serviceWorker' in navigator && 'PushManager' in window && 'Notification' in window;
const registration = async () => {
    const result = await navigator.serviceWorker.register('/service-worker.js', { updateViaCache: 'none' });
    // Ready resolves only after activation, including the first installation.
    await bounded(navigator.serviceWorker.ready);
    return result;
};
export async function getState() {
    if (!supported()) return { supported: false, permission: 'unsupported', subscribed: false, endpoint: null };
    const current = await navigator.serviceWorker.getRegistration('/');
    const subscription = await current?.pushManager.getSubscription();
    return { supported: true, permission: Notification.permission, subscribed: !!subscription && Notification.permission === 'granted', endpoint: subscription?.endpoint ?? null };
}
export async function subscribe(publicKey, prompt) {
    const state = await getState();
    if (!state.supported || (!prompt && localStorage.getItem(optOutKey) === 'true')) return { ...state, endpoint: null };
    // Request permission before awaiting network/worker operations, preserving the user's click gesture.
    const permission = prompt ? await bounded(Notification.requestPermission()) : Notification.permission;
    if (permission !== 'granted') return { ...state, permission, endpoint: null };
    const keyBytes = Uint8Array.from(atob(publicKey.replace(/-/g, '+').replace(/_/g, '/').padEnd(Math.ceil(publicKey.length / 4) * 4, '=')), c => c.charCodeAt(0));
    const worker = await registration();
    let subscription = await worker.pushManager.getSubscription();
    const oldKey = subscription?.options.applicationServerKey;
    if (subscription && oldKey && (oldKey.byteLength !== keyBytes.length || new Uint8Array(oldKey).some((byte, index) => byte !== keyBytes[index]))) {
        await subscription.unsubscribe(); subscription = null;
    }
    subscription ??= await bounded(worker.pushManager.subscribe({ userVisibleOnly: true, applicationServerKey: keyBytes }));
    if (prompt) localStorage.removeItem(optOutKey);
    const json = subscription.toJSON();
    return { supported: true, permission, endpoint: json.endpoint, p256dh: json.keys.p256dh, auth: json.keys.auth };
}
export async function disable() {
    localStorage.setItem(optOutKey, 'true');
    const worker = await navigator.serviceWorker.getRegistration('/');
    const subscription = await worker?.pushManager.getSubscription();
    if (subscription) await subscription.unsubscribe();
    for (const notification of await worker?.getNotifications() ?? []) notification.close();
}
