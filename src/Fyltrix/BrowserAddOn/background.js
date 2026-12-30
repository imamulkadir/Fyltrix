// Offers downloads to Fyltrix. The browser's own download is given up only after Fyltrix has taken the file; whatever goes wrong
// before that, the browser simply goes on with it.
'use strict';
const HOST = 'com.fyltrix.downloads';
const own = new Map(); // addresses the browser shall keep, until when: Fyltrix has refused them just now
const keep = url => own.set(url, Date.now() + 30000);
const isOwn = url => { const until = own.get(url) || 0; own.delete(url); return until > Date.now(); };
let heldUntil = 0; // the key that leaves downloads to the browser was down at the last click

const isOn = async () => (await chrome.storage.local.get({ on: true })).on;

/** Fyltrix shows in its Settings in which browser the add-on is. */
function browser() {
  return (navigator.userAgentData?.brands || []).map(b => b.brand).join(', ');
}

/** One message to Fyltrix; the answer's state is ready, taken, cancelled or refused. */
function ask(message) {
  return new Promise(resolve => {
    let port;
    const end = answer => { if (answer.options) chrome.storage.local.set({ options: answer.options, asked: Date.now() }); resolve(answer); try { port?.disconnect(); } catch { } };
    try { port = chrome.runtime.connectNative(HOST); } catch (e) { end({ state: 'refused', why: String(e) }); return; }
    port.onMessage.addListener(answer => { if (answer.state !== 'asking') end(answer); });
    port.onDisconnect.addListener(() => end({ state: 'refused', why: chrome.runtime.lastError?.message || 'Fyltrix has gone.' }));
    port.postMessage({ browser: browser(), addOn: chrome.runtime.getManifest().version, ...message });
  });
}

/** The cookies the browser would send to this address: without them a site where one is signed in doesn't give the file. */
async function cookiesFor(url) {
  try { return (await chrome.cookies.getAll({ url })).map(c => `${c.name}=${c.value}`).join('; '); } catch { return ''; }
}

async function offer(url, more) {
  const answer = await ask({ type: 'download', url, agent: navigator.userAgent, cookies: await cookiesFor(url), ...more });
  await chrome.storage.session.set({ last: { state: answer.state, why: answer.why || '', name: more.name || url } });
  return answer;
}

async function wanted(item) {
  const url = item.finalUrl || item.url;
  if (item.byExtensionId === chrome.runtime.id || isOwn(url) || isOwn(item.url) || heldUntil > Date.now()) return false;
  if (!/^https?:/i.test(url) || item.incognito || item.state !== 'in_progress') return false; // blob: and data: exist only in the page
  return isOn();
}

chrome.downloads.onDeterminingFilename.addListener((item, suggest) => {
  (async () => {
    if (!await wanted(item)) return false;
    const size = item.fileSize > 0 ? item.fileSize : item.totalBytes > 0 ? item.totalBytes : -1;
    const answer = await offer(item.finalUrl || item.url, { name: item.filename.split(/[\\/]/).pop(), size, mime: item.mime, referrer: item.referrer });
    return answer.state === 'taken' || answer.state === 'cancelled';
  })().catch(() => false).then(async given => {
    if (given) try { await chrome.downloads.cancel(item.id); await chrome.downloads.erase({ id: item.id }); return; } catch { }
    suggest();
  });
  return true; // the name follows; until then nothing is put into the Downloads folder
});

function menus() {
  chrome.contextMenus.removeAll(() => chrome.contextMenus.create({ id: 'fyltrix', title: 'Download with Fyltrix', contexts: ['link', 'image', 'video', 'audio'], targetUrlPatterns: ['http://*/*', 'https://*/*'] }));
}
const started = () => { menus(); ask({ type: 'hello' }); };
chrome.runtime.onInstalled.addListener(started);
chrome.runtime.onStartup.addListener(started);
chrome.contextMenus.onClicked.addListener(async (info, tab) => {
  const url = info.srcUrl && info.mediaType ? info.srcUrl : info.linkUrl;
  if (!url || !/^https?:/i.test(url)) return;
  const answer = await offer(url, { size: -1, referrer: info.frameUrl || info.pageUrl });
  if (answer.state !== 'refused') return;
  keep(url);
  chrome.downloads.download({ url }).catch(() => own.delete(url));
});

chrome.runtime.onMessage.addListener((message, sender, reply) => {
  if (message.held) { heldUntil = Date.now() + 4000; return false; }
  if (message === 'hello') { ask({ type: 'hello' }).then(reply); return true; }
  if (!message.click || sender.tab?.incognito) { reply(false); return false; }
  offer(message.click, { size: -1, referrer: message.page, click: true }).then(answer => {
    const given = answer.state === 'taken' || answer.state === 'cancelled';
    if (!given) keep(message.click); // the browser may download it now: not offered a second time
    reply(given);
  }, () => reply(false));
  return true;
});

// changed settings reach the add-on with every answer; without one, now and then when a page is opened
chrome.tabs.onUpdated.addListener(async (_, change) => {
  if (change.status !== 'complete') return;
  const { asked } = await chrome.storage.local.get({ asked: 0 });
  if (Date.now() - asked < 10 * 60 * 1000) return;
  await chrome.storage.local.set({ asked: Date.now() }); // not again for each page when Fyltrix doesn't answer
  ask({ type: 'hello' });
});
