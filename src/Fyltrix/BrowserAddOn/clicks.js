// In every page: a click on a link to a video or music would play it in the browser. As download managers do, it is offered to Fyltrix
// instead. A held key (Alt, unless chosen otherwise in Fyltrix) leaves everything to the browser.
'use strict';
let options = { clicks: true, types: [], key: 'Alt' }, on = true;
const take = s => { if (s.options) options = s.options; if ('on' in s) on = s.on; };
chrome.storage.local.get({ on: true, options }).then(take);
chrome.storage.onChanged.addListener(changes => take(Object.fromEntries(Object.entries(changes).map(([k, v]) => [k, v.newValue]))));

const heldKeys = e => [['Alt', e.altKey], ['Ctrl', e.ctrlKey || e.metaKey], ['Shift', e.shiftKey]].filter(k => k[1]).map(k => k[0]);

/** The file a link leads to, when it is one of the chosen types. */
function mediaLink(e) {
  const link = e.composedPath().find(n => n instanceof HTMLAnchorElement && n.href);
  if (!link || !/^https?:$/.test(link.protocol)) return null;
  const type = /\.([a-z0-9]{1,10})$/i.exec(link.pathname)?.[1].toLowerCase();
  return type && options.types.includes(type) ? link : null;
}

// a download the browser starts itself a moment later (a file it can't show) stays there, too
for (const kind of ['pointerdown', 'keydown'])
  window.addEventListener(kind, e => { if (e.isTrusted && options.key !== 'None' && heldKeys(e).includes(options.key) && (kind === 'pointerdown' || e.key === 'Enter')) tell({ held: true }); }, true);

// last of all listeners: what the page does with its own link comes first
window.addEventListener('click', e => {
  if (!e.isTrusted || e.defaultPrevented || e.button !== 0 || !on || !options.clicks || heldKeys(e).length > 0) return;
  const link = mediaLink(e);
  if (!link) return;
  e.preventDefault();
  tell({ click: link.href, page: location.href }).then(given => { if (!given) link.click(); }); // Fyltrix can't get it: as if nothing had happened
});

/** False also when the add-on was updated meanwhile and this page still has the old part. */
async function tell(message) { try { return await chrome.runtime.sendMessage(message); } catch { return false; } }
