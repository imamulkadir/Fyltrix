'use strict';
const on = document.getElementById('on'), state = document.getElementById('state'), last = document.getElementById('last');
chrome.storage.local.get({ on: true }).then(s => { on.checked = s.on; });
on.addEventListener('change', () => chrome.storage.local.set({ on: on.checked }));
chrome.runtime.sendMessage('hello').then(a => {
  const key = a?.options?.key;
  state.textContent = a?.state === 'ready' ? `Connected to Fyltrix ${a.version}.` + (key && key !== 'None' ? ` Hold ${key} while you click to use the browser instead.` : '') : 'Not connected. In Fyltrix, open Settings > Downloads and connect this browser.';
});
chrome.storage.session.get('last').then(({ last: l }) => {
  if (l?.state !== 'refused') return;
  last.hidden = false;
  last.textContent = `The browser kept "${l.name}": ${l.why}`;
});
