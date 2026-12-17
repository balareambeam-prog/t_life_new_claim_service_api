// FCM test page + mock app. Development only (served from wwwroot/fcm-test).
import { initializeApp } from 'https://www.gstatic.com/firebasejs/10.14.1/firebase-app.js';
import { getMessaging, getToken, deleteToken, onMessage, isSupported } from 'https://www.gstatic.com/firebasejs/10.14.1/firebase-messaging.js';

const LS = {
  config: 'fcmTest.config',
  vapid: 'fcmTest.vapid',
  token: 'fcmTest.token',
  inbox: 'fcmTest.inbox',
  form: 'fcmTest.form',
};
const INBOX_CACHE = 'fcm-test-inbox';
const MAX_INBOX = 100;

const $ = (id) => document.getElementById(id);
const state = {
  config: loadJson(LS.config),
  vapid: localStorage.getItem(LS.vapid) || '',
  token: localStorage.getItem(LS.token) || '',
  inbox: loadJson(LS.inbox) || [],
  filter: 'all',
  messaging: null,
  swReg: null,
};

// ---------------------------------------------------------------- setup
// init() is called at the end of this file, after every const below is initialized.

async function init() {
  wireEvents();   // first, so the buttons work even if something below fails
  if (state.config) $('cfgText').value = JSON.stringify(state.config, null, 2);
  $('vapidKey').value = state.vapid;
  $('tokenBox').value = state.token;
  $('btnCopyToken').disabled = !state.token;
  $('btnDeleteToken').disabled = !state.token;
  updatePermission();
  try {
    renderInbox();
    restoreForm();
  } catch (e) {
    log('โหลดข้อมูลเดิมไม่สำเร็จ: ' + e.message, true);
  }
  tickClock();
  setInterval(tickClock, 15000);

  if (!(await isSupported())) {
    setStatus('err', 'Browser นี้ไม่รองรับ FCM');
    log('Browser นี้ไม่รองรับ Firebase Messaging (ต้องใช้ Chrome/Edge บน https หรือ localhost)', true);
    return;
  }
  if (!state.config || !state.vapid) {
    setStatus('idle', 'ยังไม่ได้ตั้งค่า');
    return;
  }

  $('btnEnable').disabled = false;
  try {
    await startFirebase();
    if (Notification.permission === 'granted') await refreshToken(false);
    else setStatus('warn', 'กด "เปิดรับ Notification"');
  } catch (e) {
    setStatus('err', 'ตั้งค่าไม่สำเร็จ');
    log('เริ่ม Firebase ไม่สำเร็จ: ' + e.message, true);
  }
  await drainBackgroundInbox();
}

async function startFirebase() {
  const app = initializeApp(state.config);
  state.messaging = getMessaging(app);

  const swUrl = 'firebase-messaging-sw.js?config=' + encodeURIComponent(JSON.stringify(state.config));
  state.swReg = await navigator.serviceWorker.register(swUrl, { scope: './' });
  await waitForActive(state.swReg);
  log('Service worker พร้อม (scope ' + state.swReg.scope + ')');

  navigator.serviceWorker.addEventListener('message', (e) => {
    if (e.data && e.data.source === 'fcm-test-sw') drainBackgroundInbox();
  });

  onMessage(state.messaging, (payload) => {
    log('ได้รับ (foreground): ' + (payload.notification?.title || payload.data?.title || payload.messageId));
    const item = addToInbox(payload, 'foreground');
    if (item) {
      showHeadsUp(item);
      if ($('chkForegroundToast').checked) showChromeNotification(item);
    }
  });
}

async function refreshToken(askPermission) {
  if (askPermission) {
    const perm = await Notification.requestPermission();
    updatePermission();
    if (perm !== 'granted') {
      setStatus('err', 'ไม่ได้รับอนุญาต');
      log('Permission = ' + perm + '. เปิดใหม่ได้ที่ไอคอนแม่กุญแจหน้า URL > Notifications > Allow', true);
      return;
    }
  }
  const token = await getToken(state.messaging, { vapidKey: state.vapid, serviceWorkerRegistration: state.swReg });
  if (!token) throw new Error('ไม่ได้ token');

  state.token = token;
  localStorage.setItem(LS.token, token);
  $('tokenBox').value = token;
  $('btnCopyToken').disabled = false;
  $('btnDeleteToken').disabled = false;
  setStatus('ok', 'พร้อมรับ Notification');
  log('ได้ token แล้ว (' + token.slice(0, 12) + '…)');
}

function waitForActive(reg) {
  if (reg.active) return Promise.resolve();
  return new Promise((resolve) => {
    const sw = reg.installing || reg.waiting;
    sw.addEventListener('statechange', () => sw.state === 'activated' && resolve());
  });
}

function parseConfig(text) {
  const trimmed = text.trim();
  try { return JSON.parse(trimmed); } catch { /* JS object literal, read key: "value" pairs */ }
  const obj = {};
  const re = /(\w+)\s*:\s*["'`]([^"'`]*)["'`]/g;
  let m;
  while ((m = re.exec(trimmed))) obj[m[1]] = m[2];
  return obj;
}

// ---------------------------------------------------------------- events

function wireEvents() {
  $('btnSaveCfg').onclick = () => {
    const cfg = parseConfig($('cfgText').value);
    const missing = ['apiKey', 'projectId', 'messagingSenderId', 'appId'].filter((k) => !cfg[k]);
    const vapid = $('vapidKey').value.trim();
    if (missing.length) return log('firebaseConfig ขาด: ' + missing.join(', '), true);
    if (!vapid) return log('ใส่ VAPID key ด้วย', true);
    localStorage.setItem(LS.config, JSON.stringify(cfg));
    localStorage.setItem(LS.vapid, vapid);
    location.reload();
  };

  $('btnClearCfg').onclick = async () => {
    [LS.config, LS.vapid, LS.token].forEach((k) => localStorage.removeItem(k));
    const regs = await navigator.serviceWorker.getRegistrations();
    await Promise.all(regs.filter((r) => r.scope.includes('/fcm-test/')).map((r) => r.unregister()));
    location.reload();
  };

  $('btnEnable').onclick = async () => {
    try { await refreshToken(true); } catch (e) { setStatus('err', 'ขอ token ไม่สำเร็จ'); log('ขอ token ไม่สำเร็จ: ' + e.message, true); }
  };

  $('btnDeleteToken').onclick = async () => {
    try { if (state.messaging) await deleteToken(state.messaging); } catch (e) { log('ลบ token: ' + e.message, true); }
    state.token = '';
    localStorage.removeItem(LS.token);
    $('tokenBox').value = '';
    $('btnCopyToken').disabled = true;
    $('btnDeleteToken').disabled = true;
    setStatus('warn', 'ลบ token แล้ว');
    log('ลบ token แล้ว: FCM จะตอบ UNREGISTERED ถ้าส่งไปที่ token เดิม');
  };

  $('btnCopyToken').onclick = async () => {
    await navigator.clipboard.writeText(state.token);
    phoneToast('Copy token แล้ว');
  };

  $('btnMarkAll').onclick = () => { state.inbox.forEach((m) => (m.read = true)); saveInbox(); renderInbox(); };
  $('btnClearInbox').onclick = () => { state.inbox = []; saveInbox(); renderInbox(); };
  $('headsUp').onclick = () => ($('headsUp').hidden = true);

  document.querySelectorAll('input[name=mode]').forEach((r) => (r.onchange = updateModeRows));
  updateModeRows();

  $('btnPresetSimple').onclick = () => fillForm(PRESETS.simple);
  $('btnPresetPromo').onclick = () => fillForm(PRESETS.promo);
  $('btnPresetClaim').onclick = () => fillForm(PRESETS.claim);
  $('btnSubscribe').onclick = () => manageTopic('SubscribeTopic');
  $('btnUnsubscribe').onclick = () => manageTopic('UnsubscribeTopic');
  $('sendForm').onsubmit = (e) => { e.preventDefault(); send(); };
  $('sendForm').oninput = saveForm;
}

function updateModeRows() {
  const mode = currentMode();
  $('extraTokensRow').hidden = mode !== 'broadcast';
  $('topicRow').hidden = mode !== 'topic';
  $('sendHint').textContent = mode === 'topic'
    ? 'ส่งให้ทุกเครื่องที่ subscribe topic นี้ (subscribe แล้วรอ ~1 นาที)'
    : state.token ? 'ส่งไปที่ token ของ browser นี้' : 'ยังไม่มี token: กด "เปิดรับ Notification" ก่อน';
}

const currentMode = () => document.querySelector('input[name=mode]:checked').value;

// ---------------------------------------------------------------- send (calls this API)

async function send() {
  const content = readContent();
  if (!content) return;
  const mode = currentMode();

  if (mode === 'device') {
    if (!state.token) return showResponse(0, { message: 'ยังไม่มี token ของ browser นี้' });
    await callApi('SendToDevice', { token: state.token, ...content });
  } else if (mode === 'broadcast') {
    const extra = $('extraTokens').value.split(/\s+/).map((t) => t.trim()).filter(Boolean);
    const tokens = [state.token, ...extra].filter(Boolean);
    if (!tokens.length) return showResponse(0, { message: 'ไม่มี token' });
    await callApi('BroadcastToDevices', { tokens, ...content });
  } else {
    await callApi('SendToTopic', { topic: $('topic').value.trim(), ...content });
  }
}

async function manageTopic(action) {
  if (!state.token) return showResponse(0, { message: 'ยังไม่มี token ของ browser นี้' });
  await callApi(action, { topic: $('topic').value.trim(), tokens: [state.token] });
}

function readContent() {
  let data;
  const rawData = $('fData').value.trim();
  if (rawData) {
    try { data = JSON.parse(rawData); } catch { showResponse(0, { message: 'data ไม่ใช่ JSON ที่ถูกต้อง' }); return null; }
  }
  const v = (id) => $(id).value.trim() || undefined;
  return {
    title: v('fTitle'),
    body: $('fBody').value.trim() || undefined,
    image_url: v('fImage'),
    icon_url: v('fIcon'),
    click_url: v('fClickUrl'),
    click_label: v('fClickLabel'),
    reference: v('fReference'),
    category: v('fCategory'),
    data,
    priority: 'High',
  };
}

async function callApi(action, body) {
  $('btnSend').disabled = true;
  try {
    const res = await fetch('/api/Notification/' + action, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(body),
    });
    const json = await res.json().catch(() => null);
    showResponse(res.status, json);
  } catch (e) {
    showResponse(0, { message: 'เรียก API ไม่ได้: ' + e.message });
  } finally {
    $('btnSend').disabled = false;
  }
}

function showResponse(status, json) {
  $('apiResponse').textContent = (status ? 'HTTP ' + status + '\n' : '') + JSON.stringify(json, null, 2);
}

// ---------------------------------------------------------------- inbox (mock app)

function addToInbox(payload, via, receivedAt) {
  const d = payload.data || {};
  const n = payload.notification || {};
  const id = d.notification_id || payload.messageId || String(Date.now());
  if (state.inbox.some((m) => m.id === id)) return null;

  const item = {
    id,
    title: d.title || n.title || '(no title)',
    body: d.body || n.body || '',
    imageUrl: replaceBlocked(d.image_url || n.image, d.category === 'claim' ? '' : SAMPLE_IMG.banner),
    iconUrl: replaceBlocked(d.icon_url, d.category === 'claim' ? SAMPLE_IMG.iconClaim : SAMPLE_IMG.iconPromo),
    clickUrl: d.click_url || '',
    clickLabel: d.click_label || '',
    reference: d.reference || '',
    category: d.category || '',
    sentAt: d.sent_at || receivedAt || new Date().toISOString(),
    from: payload.from || '',
    via,
    read: false,
    extra: Object.fromEntries(Object.entries(d).filter(([k]) => !KNOWN_KEYS.includes(k))),
  };
  state.inbox.unshift(item);
  state.inbox = state.inbox.slice(0, MAX_INBOX);
  saveInbox();
  renderInbox();
  return item;
}

const KNOWN_KEYS = ['notification_id', 'sent_at', 'title', 'body', 'image_url', 'icon_url', 'click_url', 'click_label', 'reference', 'category'];

async function drainBackgroundInbox() {
  if (!('caches' in window)) return;
  const cache = await caches.open(INBOX_CACHE);
  const keys = await cache.keys();
  for (const req of keys) {
    const res = await cache.match(req);
    try {
      const { payload, receivedAt } = await res.json();
      if (addToInbox(payload, 'background', receivedAt)) log('ได้รับ (background): ' + (payload.data?.title || payload.notification?.title));
    } catch { /* ignore bad entry */ }
    await cache.delete(req);
  }
}

function renderInbox() {
  const list = $('inbox');
  const categories = [...new Set(state.inbox.map((m) => m.category).filter(Boolean))];
  if (state.filter !== 'all' && !categories.includes(state.filter)) state.filter = 'all';
  renderChips(categories);

  const items = state.inbox.filter((m) => state.filter === 'all' || m.category === state.filter);
  list.replaceChildren(...items.map(renderCard));
  $('emptyInbox').hidden = items.length > 0;
  list.hidden = items.length === 0;

  const unread = state.inbox.filter((m) => !m.read).length;
  $('unreadBadge').hidden = unread === 0;
  $('unreadBadge').textContent = unread > 99 ? '99+' : String(unread);
}

function renderChips(categories) {
  const chips = ['all', ...categories].map((c) => {
    const b = el('button', 'chip' + (state.filter === c ? ' active' : ''), c === 'all' ? 'ทั้งหมด' : c);
    b.onclick = () => { state.filter = c; renderInbox(); };
    return b;
  });
  $('chips').replaceChildren(...chips);
}

function renderCard(m) {
  const row = el('div', 'msg' + (m.read ? '' : ' unread'));

  row.append(m.iconUrl && isHttps(m.iconUrl) ? img('msg-icon', m.iconUrl) : el('div', 'msg-icon', '📢'));

  const main = el('div', 'msg-main');
  const bubble = el('div', 'msg-bubble');
  bubble.append(el('div', 'msg-title', m.title), el('div', 'msg-body', m.body));

  if (m.clickUrl) {
    const a = el('a', 'msg-click', m.clickLabel || 'Click');
    a.href = '#';
    a.onclick = (e) => { e.preventDefault(); e.stopPropagation(); markRead(m); openLink(m.clickUrl); };
    bubble.append(a);
  }
  if (m.imageUrl && isHttps(m.imageUrl)) bubble.append(img('msg-image', m.imageUrl));
  bubble.onclick = () => markRead(m);
  main.append(bubble);

  if (m.reference) main.append(el('div', 'msg-ref', m.reference));

  const meta = el('div', 'msg-meta');
  meta.append(el('span', '', formatTime(m.sentAt)));
  if (m.category) meta.append(el('span', 'msg-tag', m.category));
  meta.append(el('span', 'msg-tag', m.via));
  if (m.from && m.from.startsWith('/topics/')) meta.append(el('span', 'msg-tag', m.from.replace('/topics/', 'topic: ')));
  if (Object.keys(m.extra || {}).length) meta.append(el('span', 'msg-tag', 'data: ' + JSON.stringify(m.extra)));
  main.append(meta);

  row.append(main);
  return row;
}

function markRead(m) {
  if (m.read) return;
  m.read = true;
  saveInbox();
  renderInbox();
}

function openLink(url) {
  if (isHttps(url)) window.open(url, '_blank', 'noopener');
  else phoneToast('แอปจะเปิด deep link: ' + url);
}

function showHeadsUp(m) {
  $('huTitle').textContent = m.title;
  $('huBody').textContent = m.body;
  const icon = $('huIcon');
  if (m.iconUrl && isHttps(m.iconUrl)) { icon.src = m.iconUrl; icon.style.visibility = 'visible'; }
  else { icon.removeAttribute('src'); icon.style.visibility = 'visible'; }
  const hu = $('headsUp');
  hu.hidden = false;
  clearTimeout(showHeadsUp.timer);
  showHeadsUp.timer = setTimeout(() => (hu.hidden = true), 5000);
}

function showChromeNotification(m) {
  if (Notification.permission !== 'granted' || !state.swReg) return;
  state.swReg.showNotification(m.title, {
    body: m.body,
    icon: isHttps(m.iconUrl) ? m.iconUrl : undefined,
    image: isHttps(m.imageUrl) ? m.imageUrl : undefined,
    tag: m.id,
    data: { click_url: m.clickUrl },
  });
}

// ---------------------------------------------------------------- presets

// Sample images are served by this API (wwwroot/fcm-test/img) so they load on the company network.
// The API only accepts https images: on the http profile fall back to placehold.co.
// Mobile phones cannot reach localhost: use real CDN images when testing on a device.
const SAMPLE_IMG = location.protocol === 'https:'
  ? {
      banner: `${location.origin}/fcm-test/img/promo-banner.jpg`,
      iconPromo: `${location.origin}/fcm-test/img/icon-promo.png`,
      iconClaim: `${location.origin}/fcm-test/img/icon-claim.png`,
    }
  : {
      banner: 'https://placehold.co/800x800/1b4d2c/ffffff.png?text=T+LIFE%0AHEALTH+PLAN',
      iconPromo: 'https://placehold.co/192x192/2f9e44/ffffff.png?text=T',
      iconClaim: 'https://placehold.co/192x192/1c5fa8/ffffff.png?text=C',
    };

const PRESETS = {
  // The simplest card: title + body + one image (2:1, public https).
  simple: {
    title: 'ทดสอบ noti มีรูป',
    body: 'ข้อความสั้น ๆ พร้อมรูปภาพ 1 รูป',
    image_url: 'https://placehold.co/1024x512/1b4d2c/ffffff.png?text=T+LIFE+Notification',
    icon_url: '',
    click_url: '',
    click_label: '',
    reference: '',
    category: '',
    data: '',
  },
  promo: {
    title: 'แพ็กเกจประกันสุขภาพ คุ้มครบทุกวัย!',
    body: 'Health plan for the whole family.\nCustomer with policy No. 8881712010\nSpecial offer from THB199/month or THB1,999/year.\nOffer: 1 Dec 2026 - 31 Jan 2027.\nLimit 1 offer/policy.',
    image_url: SAMPLE_IMG.banner,
    icon_url: SAMPLE_IMG.iconPromo,
    click_url: 'https://www.example.com/promotion/health-2027',
    click_label: 'Click',
    reference: '888-171-2010',
    category: 'promotion',
    data: '{ "screen": "promotion_detail", "promotion_code": "HEALTH2027" }',
  },
  claim: {
    title: 'เคลมของคุณได้รับการอนุมัติแล้ว',
    body: 'เคลมเลขที่ CL-2026-000123\nยอดอนุมัติ 12,500 บาท\nเงินจะโอนเข้าบัญชีภายใน 3 วันทำการ',
    image_url: '',
    icon_url: SAMPLE_IMG.iconClaim,
    click_url: 'tlife://claim/CL-2026-000123',
    click_label: 'ดูรายละเอียด',
    reference: 'CL-2026-000123',
    category: 'claim',
    data: '{ "claim_no": "CL-2026-000123", "screen": "claim_detail" }',
  },
};

// Image hosts the company network blocks.
const BLOCKED_IMG_HOSTS = /^https?:\/\/(picsum\.photos|fastly\.picsum\.photos|images\.unsplash\.com|source\.unsplash\.com|upload\.wikimedia\.org)\//i;

function replaceBlocked(url, fallback) {
  return url && BLOCKED_IMG_HOSTS.test(url) ? fallback : (url || '');
}

const FORM_FIELDS = { title: 'fTitle', body: 'fBody', image_url: 'fImage', icon_url: 'fIcon', click_url: 'fClickUrl', click_label: 'fClickLabel', reference: 'fReference', category: 'fCategory', data: 'fData' };

function fillForm(p) {
  Object.entries(FORM_FIELDS).forEach(([k, id]) => ($(id).value = p[k] || ''));
  saveForm();
}

function saveForm() {
  const v = Object.fromEntries(Object.entries(FORM_FIELDS).map(([k, id]) => [k, $(id).value]));
  v.topic = $('topic').value;
  v.extraTokens = $('extraTokens').value;
  localStorage.setItem(LS.form, JSON.stringify(v));
}

function restoreForm() {
  const v = loadJson(LS.form);
  if (!v) return fillForm(PRESETS.promo);

  // Older versions used picsum.photos, which the company network blocks.
  v.image_url = replaceBlocked(v.image_url, v.category === 'claim' ? '' : SAMPLE_IMG.banner);
  v.icon_url = replaceBlocked(v.icon_url, v.category === 'claim' ? SAMPLE_IMG.iconClaim : SAMPLE_IMG.iconPromo);

  // Messages already in the inbox keep the old URLs: fix them too.
  let changed = false;
  state.inbox.forEach((m) => {
    const img = replaceBlocked(m.imageUrl, m.category === 'claim' ? '' : SAMPLE_IMG.banner);
    const icon = replaceBlocked(m.iconUrl, m.category === 'claim' ? SAMPLE_IMG.iconClaim : SAMPLE_IMG.iconPromo);
    if (img !== m.imageUrl || icon !== m.iconUrl) { m.imageUrl = img; m.iconUrl = icon; changed = true; }
  });
  if (changed) { saveInbox(); renderInbox(); }

  if (v.topic) $('topic').value = v.topic;
  if (v.extraTokens) $('extraTokens').value = v.extraTokens;
  fillForm(v);
}

// ---------------------------------------------------------------- helpers

function el(tag, cls, text) {
  const e = document.createElement(tag);
  if (cls) e.className = cls;
  if (text !== undefined) e.textContent = text;
  return e;
}

function img(cls, src) {
  const i = document.createElement('img');
  i.className = cls;
  i.src = src;
  i.alt = '';
  i.loading = 'lazy';
  i.referrerPolicy = 'no-referrer';
  i.onerror = () => {
    // Make a blocked/broken image visible instead of silently showing nothing.
    const note = el('div', 'img-error', 'โหลดรูปไม่ได้: ' + src);
    note.title = 'เปิด URL นี้ในแท็บใหม่ดูว่าเครือข่ายบล็อกหรือ URL ผิด';
    if (cls === 'msg-image') i.replaceWith(note);
    else i.style.visibility = 'hidden';
    log('โหลดรูปไม่ได้: ' + src, true);
  };
  return i;
}

const isHttps = (u) => typeof u === 'string' && u.startsWith('https://');

function formatTime(iso) {
  const d = new Date(iso);
  if (isNaN(d)) return iso;
  const date = d.toLocaleDateString('en-GB', { day: 'numeric', month: 'short', year: 'numeric' });
  const time = d.toLocaleTimeString('en-GB', { hour: '2-digit', minute: '2-digit', second: '2-digit', hour12: false });
  return `${date} | ${time}`;
}

function tickClock() {
  $('clock').textContent = new Date().toLocaleTimeString('en-GB', { hour: '2-digit', minute: '2-digit', hour12: false });
}

function saveInbox() { localStorage.setItem(LS.inbox, JSON.stringify(state.inbox)); }

function loadJson(key) {
  try { return JSON.parse(localStorage.getItem(key) || 'null'); } catch { return null; }
}

function updatePermission() {
  $('permStatus').textContent = 'Notification' in window ? Notification.permission : 'ไม่รองรับ';
}

function setStatus(kind, text) {
  const s = $('globalStatus');
  s.className = 'pill pill-' + kind;
  s.textContent = text;
  updateModeRows();
}

function log(text, isError) {
  const line = el('div', isError ? 'err' : '', new Date().toLocaleTimeString('en-GB') + '  ' + text);
  $('setupLog').prepend(line);
}

function phoneToast(text) {
  const t = $('phoneToast');
  t.textContent = text;
  t.hidden = false;
  clearTimeout(phoneToast.timer);
  phoneToast.timer = setTimeout(() => (t.hidden = true), 3000);
}

// ---------------------------------------------------------------- start

init().catch((e) => log('เริ่มหน้าไม่สำเร็จ: ' + e.message, true));
