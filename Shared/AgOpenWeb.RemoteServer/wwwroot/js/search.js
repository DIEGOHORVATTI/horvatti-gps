// AgOpenWeb
// Copyright (C) 2024-2026 AgOpenWeb Contributors
// SPDX-License-Identifier: Apache-2.0
//
// The search: finds any panel, tab, button or setting by its name and shows where it is.

// The list is read from the page itself when the search opens, in the language shown, so a new
// setting is found with nothing to add here; a new panel needs its line below. A result only takes
// the operator there and marks the control: it never presses it.
const SEARCH_PLACES = {
  screenalerts: () => lnOpen('screenalerts', 'ln-screenalerts', populateScreenAlerts),
  fieldops: () => lnOpen('fieldops', 'ln-fieldops', renderFieldOps),
  fieldsandjobs: () => openFieldsAndJobs(),
  boundarymenu: () => searchTap('ft-boundary'),
  fieldbuilder: () => searchTap('ft-fieldbuilder'),
  recpath: () => searchTap('ft-recpath'),
  offsetfix: () => searchTap('ft-offsetfix'),
  importtracks: () => searchTap('ft-importtracks'),
  filemenu: () => lnOpen('filemenu', 'ln-filemenu'),
  vehtoolhub: () => lnOpen('vehtoolhub', 'ln-vehicle', refreshHub),
  vehiclecfg: () => lnOpen('vehiclecfg', 'ln-vehicle', () => populateVehicleCfg(true)),
  toolcfg: () => lnOpen('toolcfg', 'ln-vehicle', () => populateToolCfg(true)),
  autosteercfg: () => searchTap('ln-autosteer'),
  networkio: () => lnOpen('networkio', 'ln-network', renderNetworkIo),
  ntripsettings: () => openNtripSettings(),
  ntripprofiles: () => openNtripProfiles(),
  systemdata: () => searchTap('nio-gps-more'),
  tools: () => lnOpen('tools', 'ln-tools', renderToolsPanel),
  rollcorr: () => searchTap('tl-rollcorr'),
  appsettings: () => searchTap('fm-appsettings'),
  language: () => searchTap('fm-language'),
  viewsettings: () => searchTap('fm-viewsettings'),
  hotkeys: () => searchTap('fm-hotkeys'),
  logviewer: () => searchTap('fm-logviewer'),
  help: () => searchTap('fm-help'),
  about: () => searchTap('fm-about'),
  bugreport: () => searchTap('fm-bugreport'),
};
const SEARCH_LABELS = '.cfg-tab, .cfg-label, .cfg-tgl, .cfg-act, .cfg-typebtn, .fo-btn, .sa-tgl, .sa-act, .sa-opt, '
  + '.as-caphdr, .as-cardtitle, .vc-fieldcol label, .cfg-grid label, .nio-modname, .sd-k, .fb-tab, .fb-addbtn, .bm-tlbl, .of-btn';
const SEARCH_MAX = 40;
const srList = document.getElementById('sr-list'), srQ = document.getElementById('sr-q');
let srItems = [];
function searchTap(id) { document.getElementById(id).dispatchEvent(new PointerEvent('pointerdown', { bubbles: true })); }
// "Direção", "direcao" and "DIREÇÃO" are the same word to who types it.
const searchFold = s => s.normalize('NFD').replace(/\p{M}/gu, '').toLowerCase();
const searchText = el => el.textContent.replace(/\s*\([^)]*\)\s*$/, '').replace(/\s+/g, ' ').trim();
function searchOff(el) { // of a feature switched off, or not for this set-up
  for (let e = el; e && e !== document.body; e = e.parentElement) {
    if (e.style.display === 'none' && !e.classList.contains('ln-panel')) return true;
    for (const c of e.classList) if (c.startsWith('fs-') && document.body.classList.contains('fs-no-' + c.slice(3))) return true;
  }
  return false;
}
function searchIndex() {
  const items = [], seen = new Set();
  const add = (title, path, go, el, more) => {
    const k = path + '|' + title;
    if (title.length < 2 || title.length > 70 || !/\p{L}{2}/u.test(title) || seen.has(k)) return;
    seen.add(k);
    items.push({ title, path, go, el, t: searchFold(title), all: searchFold(title + ' ' + path + ' ' + (more || '')) });
  };
  for (const b of document.querySelectorAll('#bottomnav .bn-bar .bn-btn, #bn-flyout-more .bn-btn, #rightnav .rn-btn')) {
    const more = !!b.closest('#bn-flyout-more'), name = b.querySelector('.nb');
    if (!name || b.id === 'rn-contour') continue;
    add(name.textContent, tr('Work screen', {}) + (more ? ' › ' + tr('More', {}) : ''),
      () => { lnCloseAll(); if (requireField() && more) searchTap('bn-more'); }, b, b.title);
  }
  for (const [id, go] of Object.entries(SEARCH_PLACES)) {
    const panel = document.getElementById(id), head = panel.querySelector('.ln-hdr-title, .as-title');
    const where = head ? searchText(head) : tr('AutoSteer', {});
    add(where, '', go, null);
    for (const el of panel.querySelectorAll(SEARCH_LABELS)) {
      if (searchOff(el)) continue;
      const tabs = searchTabs(el).map(t => searchText(t) || t.title).filter(Boolean); // some tabs are a picture
      add(searchText(el), [where, ...tabs].join(' › '), go, el, el.title);
    }
  }
  return items;
}
// The tabs that hold an element, the outer one first.
function searchTabs(el) {
  const tabs = [];
  for (let b = el.parentElement; b; b = b.parentElement) {
    const t = b.classList.contains('cfg-body') && b.id && document.querySelector('.cfg-tab[data-tab="' + b.id + '"]');
    if (t) tabs.unshift(t);
  }
  return tabs;
}
function searchFind(q) {
  const words = searchFold(q).split(/\s+/).filter(Boolean);
  if (!words.length) return srItems.filter(i => !i.path); // nothing typed: the panels
  const rank = i => i.t.startsWith(words[0]) ? 0 : words.every(w => i.t.includes(w)) ? 1 : 2;
  return srItems.filter(i => words.every(w => i.all.includes(w)))
    .map(i => [rank(i), i]).sort((a, b) => a[0] - b[0]).slice(0, SEARCH_MAX).map(r => r[1]);
}
function renderSearch() {
  const q = srQ.value.trim(), found = searchFind(q), w = searchFold(q).split(/\s+/)[0];
  srList.textContent = '';
  if (!found.length) {
    const p = document.createElement('p'); p.textContent = tr('Nothing found for "{q}". Try another word.', { q });
    srList.append(p); return;
  }
  for (const i of found) {
    const b = document.createElement('button'), t = document.createElement('span');
    b.className = 'sr-item'; b.translate = false;
    // The match is marked only where folding kept the letters in their places.
    const at = w && i.t.length === i.title.length ? i.t.indexOf(w) : -1;
    if (at < 0) t.textContent = i.title;
    else {
      const m = document.createElement('mark'); m.textContent = i.title.slice(at, at + w.length);
      t.append(i.title.slice(0, at), m, i.title.slice(at + w.length));
    }
    b.append(t);
    if (i.path) { const s = document.createElement('small'); s.textContent = i.path; b.append(s); }
    b.addEventListener('click', () => searchGo(i)); // a click: a finger that scrolls the list opens nothing
    srList.append(b);
  }
  srList.scrollTop = 0;
}
function searchGo(i) {
  lnCloseAll();
  i.go();
  if (!i.el) return;
  for (const t of searchTabs(i.el)) t.dispatchEvent(new PointerEvent('pointerdown', { bubbles: true }));
  // The AutoSteer panel opens on its left half.
  if (i.el.closest('.as-right') && !asPanel.classList.contains('expanded')) searchTap('as-expand');
  if (!i.el.offsetParent) return; // not for this vehicle or tool: its page is open
  i.el.scrollIntoView({ block: 'center' });
  i.el.classList.add('sr-found');
  setTimeout(() => i.el.classList.remove('sr-found'), 3500);
}
function openSearch() {
  lnOpen('search', 'ln-search');
  srItems = searchIndex();
  srQ.value = ''; renderSearch();
  setTimeout(() => srQ.focus(), 0); // after the tap that opened it, which would take the focus back
}
document.getElementById('ln-search').addEventListener('pointerdown', e => {
  e.stopPropagation();
  if (document.getElementById('search').classList.contains('open')) lnCloseAll(); else openSearch();
});
srQ.addEventListener('input', renderSearch);
document.getElementById('search').addEventListener('keydown', e => {
  e.stopPropagation();
  const items = [...srList.querySelectorAll('.sr-item')], at = items.indexOf(document.activeElement);
  if (e.key === 'Escape') lnCloseAll();
  else if (e.key === 'Enter' && at < 0 && items.length) items[0].click();
  else if (e.key === 'ArrowDown' && items.length) items[Math.min(at + 1, items.length - 1)].focus();
  else if (e.key === 'ArrowUp') (at > 0 ? items[at - 1] : srQ).focus();
  else return;
  e.preventDefault();
});
addEventListener('keydown', e => {
  if (!(e.ctrlKey || e.metaKey) || e.key.toLowerCase() !== 'k') return;
  e.preventDefault(); openSearch();
});
