/* FCM test page service worker (scope /fcm-test/).
 * The Firebase web config comes in the registration URL (?config=...), see app.js.
 * Background messages (page hidden or closed): Firebase shows the Chrome notification from the
 * notification/webpush block; this worker also keeps the payload for the mock app inbox. */

const INBOX_CACHE = 'fcm-test-inbox';

// Registered before the Firebase scripts so it runs first.
self.addEventListener('notificationclick', (event) => {
  const data = event.notification.data || {};
  const fcm = data.FCM_MSG;

  // Firebase opens webpush.fcm_options.link (https click_url) itself.
  if (fcm && fcm.fcmOptions && fcm.fcmOptions.link) return;

  event.stopImmediatePropagation();
  event.notification.close();

  const clickUrl = (fcm && fcm.data && fcm.data.click_url) || data.click_url;
  const target = clickUrl && clickUrl.startsWith('https://') ? clickUrl : self.registration.scope;
  event.waitUntil(openOrFocus(target));
});

importScripts('https://www.gstatic.com/firebasejs/10.14.1/firebase-app-compat.js');
importScripts('https://www.gstatic.com/firebasejs/10.14.1/firebase-messaging-compat.js');

self.addEventListener('install', () => self.skipWaiting());
self.addEventListener('activate', (event) => event.waitUntil(self.clients.claim()));

const config = readConfig();
if (config && config.apiKey) {
  firebase.initializeApp(config);
  const messaging = firebase.messaging();

  messaging.onBackgroundMessage(async (payload) => {
    await storeForInbox(payload);
    const clients = await self.clients.matchAll({ type: 'window', includeUncontrolled: true });
    clients.forEach((c) => c.postMessage({ source: 'fcm-test-sw', type: 'background-message' }));
  });
}

function readConfig() {
  try {
    return JSON.parse(new URL(self.location.href).searchParams.get('config') || 'null');
  } catch {
    return null;
  }
}

async function storeForInbox(payload) {
  const cache = await caches.open(INBOX_CACHE);
  const key = `./inbox/${Date.now()}-${Math.random().toString(36).slice(2)}`;
  await cache.put(key, new Response(JSON.stringify({ payload, receivedAt: new Date().toISOString(), via: 'background' }),
    { headers: { 'Content-Type': 'application/json' } }));
}

async function openOrFocus(url) {
  const clients = await self.clients.matchAll({ type: 'window', includeUncontrolled: true });
  const existing = clients.find((c) => c.url.startsWith(url));
  if (existing) return existing.focus();
  return self.clients.openWindow(url);
}
