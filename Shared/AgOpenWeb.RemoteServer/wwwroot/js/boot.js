// AgOpenWeb
// Copyright (C) 2026 AgOpenWeb Contributors
// SPDX-License-Identifier: Apache-2.0
//
// The start-up screen (#boot, css/brand.css): gone once the host's settings are in and the map can
// draw; the tractor under the logo drives as far as the loading has come. The logo is drawn to its end the first time only; a reload in the field does not wait for
// it. If neither comes, the stylesheet takes the screen away after 8 s.
(() => {
  const boot = document.getElementById('boot');
  let seen = false;
  try { seen = !!sessionStorage.getItem('booted'); sessionStorage.setItem('booted', '1'); } catch { /* storage off */ }
  let until = performance.now() + (seen ? 0 : 1500), arrived = false;
  const timer = setInterval(() => {
    // config, CK and skSurface are js/core.js's, loaded after this file.
    if (typeof config === 'undefined') return;
    const steps = [CK, config, skSurface].filter(Boolean).length;
    boot.style.setProperty('--p', 0.1 + 0.3 * steps);
    if (steps < 3) return;
    if (!arrived) { // the first time, the tractor gets to the end of its row
      arrived = true;
      if (!seen) until = Math.max(until, performance.now() + 500);
    }
    if ( performance.now() < until) return;
    clearInterval(timer);
    boot.classList.add('done');
  }, 50);
})();
