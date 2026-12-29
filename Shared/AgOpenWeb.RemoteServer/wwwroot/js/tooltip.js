// AgOpenWeb
// Copyright (C) 2024-2026 AgOpenWeb Contributors
// SPDX-License-Identifier: Apache-2.0
//
// The help balloon: an element's title, large enough to read in the cab.

// Shown in place of the browser's own, which is small, slow and never seen on a touch screen:
// with a mouse resting on the button, or with a finger held on it. The title is taken off while
// the balloon is there (or both would show) and put back after.
const tipBox = document.createElement('div');
tipBox.id = 'tip'; tipBox.setAttribute('role', 'tooltip'); tipBox.hidden = true;
document.body.appendChild(tipBox);
let tipFor = null, tipText = '', tipTimer = 0;
function tipHide() {
  clearTimeout(tipTimer);
  if (tipFor && !tipFor.title) tipFor.title = tipText;
  tipFor = null; tipBox.hidden = true;
}
function tipShow() {
  if (!tipFor.isConnected) { tipHide(); return; }
  tipFor.removeAttribute('title');
  tipBox.textContent = tipText; tipBox.hidden = false;
  tipBox.style.left = tipBox.style.top = '0';
  const b = tipFor.getBoundingClientRect(), t = tipBox.getBoundingClientRect();
  // The balloon is measured and set in its own pixels: the UI size zooms the page.
  const z = t.width / tipBox.offsetWidth || 1, gap = 8;
  // Over its button (or under, at the top of the screen); beside it on the side bars, not on its neighbour.
  let x = b.left + (b.width - t.width) / 2, y = b.top - t.height - gap;
  if (tipFor.closest('#leftnav, #rightnav')) {
    x = tipFor.closest('#leftnav') ? b.right + gap : b.left - t.width - gap;
    y = b.top + (b.height - t.height) / 2;
  } else if (y < 0) y = b.bottom + gap;
  x = Math.min(Math.max(x, gap), innerWidth - t.width - gap);
  y = Math.min(Math.max(y, gap), innerHeight - t.height - gap);
  tipBox.style.left = x / z + 'px'; tipBox.style.top = y / z + 'px';
}
function tipStart(e, wait) {
  const el = e.target instanceof Element ? e.target.closest('[title]') : null;
  if (!el || !el.title) return;
  tipHide();
  tipFor = el; tipText = el.title;
  tipTimer = setTimeout(tipShow, wait);
}
// Capturing: the bars stop these events before they reach the window.
addEventListener('pointerover', e => {
  if (e.pointerType !== 'mouse' || (tipFor && tipFor.contains(e.target))) return;
  tipHide(); tipStart(e, 450);
}, true);
addEventListener('pointerdown', e => { tipHide(); if (e.pointerType === 'touch') tipStart(e, 500); }, true);
for (const ev of ['pointerup', 'pointercancel', 'blur'])
  addEventListener(ev, e => { if (e.pointerType !== 'mouse') tipHide(); }, true);
