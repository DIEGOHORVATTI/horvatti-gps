// AgOpenWeb
// Copyright (C) 2026 AgOpenWeb Contributors
// SPDX-License-Identifier: Apache-2.0
//
// The start-up screen (#boot, css/brand.css): gone once the host's settings are in and the map can
// draw. The logo is drawn to its end the first time only; a reload in the field does not wait for
// it. If neither comes, the stylesheet takes the screen away after 8 s.
(() => {
  const boot = document.getElementById('boot');
  let seen = false;
  try { seen = !!sessionStorage.getItem('booted'); sessionStorage.setItem('booted', '1'); } catch { /* storage off */ }
  const until = performance.now() + (seen ? 0 : 1500);
  const timer = setInterval(() => {
    // config and skSurface are js/core.js's, loaded after this file.
    const ready = typeof config !== 'undefined' && config && skSurface;
    if (!ready || performance.now() < until) return;
    clearInterval(timer);
    boot.classList.add('done');
  }, 50);
})();
