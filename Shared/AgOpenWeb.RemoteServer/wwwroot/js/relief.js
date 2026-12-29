// AgOpenWeb
// Copyright (C) 2024-2026 AgOpenWeb Contributors
// SPDX-License-Identifier: Apache-2.0
//
// The relief map: the field's height, coloured from low to high, where the vehicle drove with an RTK fix.
// The host logs the points (ElevationLogService) and hands on the rows added since the last ask.

const RELIEF_CELL = 4, RELIEF_REACH = 20, RELIEF_MAX_PX = 512; // m, m, px a side
const RELIEF_LEAST_SPAN = 1; // m: flatter than this, the RTK's own centimetres would look like hills
const RELIEF_ASK_MS = 10000, RELIEF_ALPHA = 190;
// Viridis: its lightness only grows with the height, so it reads in the sun and to the colour-blind.
const RELIEF_COLOURS = [[68, 1, 84], [59, 82, 139], [33, 145, 140], [94, 201, 98], [253, 231, 37]];
const relief = { field: null, from: 0, cells: new Map(), busy: false, askAt: 0, img: null };
let reliefOn = false; // this screen's choice (Screen & Alerts > Relief Map)
try { reliefOn = localStorage.getItem('reliefMap') === '1'; } catch { /* storage off */ }
function setReliefOn(on) {
  reliefOn = on;
  relief.askAt = 0;
  try { localStorage.setItem('reliefMap', on ? '1' : '0'); } catch { /* storage off */ }
}
function clearRelief(field) {
  if (relief.img && relief.img.skImg) relief.img.skImg.delete();
  Object.assign(relief, { field, from: 0, cells: new Map(), askAt: 0, img: null });
}
// Rows of elevation.csv: latitude, longitude, elevation, fix quality, ... Only an RTK fix (4) has a height
// good to a few centimetres. Returns how many were taken.
function addReliefRows(csv) {
  let taken = 0;
  for (const row of csv.split('\n')) {
    const [lat, lon, h, fix] = row.split(',').map(Number);
    if (fix !== 4 || !Number.isFinite(lat + lon + h)) continue;
    const x = Math.floor(lonToE(lon) / RELIEF_CELL), y = Math.floor(latToN(lat) / RELIEF_CELL);
    if (Math.hypot(x, y) * RELIEF_CELL > 20000) continue; // not in this field
    const key = x + ',' + y, c = relief.cells.get(key);
    // ponytail: a plain mean of every pass; a base moved between two jobs shows as a step, level the jobs if it does
    if (c) { c.sum += h; c.n++; } else relief.cells.set(key, { x, y, sum: h, n: 1 });
    taken++;
  }
  return taken;
}
// The cells as a square picture: each spreads to RELIEF_REACH, so the ground between two passes is filled
// from both, the nearer counting more. px: the picture's RGBA, w: its side, x, y: its south-west cell, k: cells a pixel.
function reliefPicture(cells) {
  let x0 = Infinity, y0 = Infinity, x1 = -Infinity, y1 = -Infinity;
  for (const c of cells) { x0 = Math.min(x0, c.x); x1 = Math.max(x1, c.x); y0 = Math.min(y0, c.y); y1 = Math.max(y1, c.y); }
  const pad = RELIEF_REACH / RELIEF_CELL, side = Math.max(x1 - x0, y1 - y0) + 1 + 2 * pad;
  const k = Math.ceil(side / RELIEF_MAX_PX), w = Math.ceil(side / k), r = Math.max(1, Math.round(pad / k));
  x0 -= pad; y0 -= pad;
  const sum = new Float64Array(w * w), weight = new Float64Array(w * w);
  for (const c of cells) {
    const cx = Math.floor((c.x - x0) / k), cy = Math.floor((c.y - y0) / k), h = c.sum / c.n;
    for (let y = Math.max(0, cy - r); y <= Math.min(w - 1, cy + r); y++)
      for (let x = Math.max(0, cx - r); x <= Math.min(w - 1, cx + r); x++) {
        const d2 = (x - cx) ** 2 + (y - cy) ** 2;
        if (d2 > r * r) continue;
        const f = 1 / (d2 + 0.25) ** 2;
        sum[y * w + x] += h * f; weight[y * w + x] += f;
      }
  }
  let low = Infinity, high = -Infinity;
  for (let i = 0; i < sum.length; i++) if (weight[i]) { const h = sum[i] /= weight[i]; low = Math.min(low, h); high = Math.max(high, h); }
  const span = Math.max(high - low, RELIEF_LEAST_SPAN), px = new Uint8ClampedArray(4 * w * w), last = RELIEF_COLOURS.length - 1;
  for (let i = 0; i < sum.length; i++) {
    if (!weight[i]) continue;
    const t = (sum[i] - low) / span * last, j = Math.min(last - 1, Math.floor(t)), o = 4 * ((w - 1 - Math.floor(i / w)) * w + i % w); // north up
    for (let ch = 0; ch < 3; ch++) px[o + ch] = RELIEF_COLOURS[j][ch] + (RELIEF_COLOURS[j + 1][ch] - RELIEF_COLOURS[j][ch]) * (t - j);
    px[o + 3] = RELIEF_ALPHA;
  }
  return { px, w, x: x0, y: y0, k, low, high, span };
}
async function askRelief() {
  relief.busy = true;
  const field = relief.field;
  try {
    const r = await fetch('/elevation/' + relief.from, { cache: 'no-store' });
    const csv = r.ok ? await r.text() : '';
    if (field !== relief.field) return; // another field was opened meanwhile
    if (r.status === 416) { clearRelief(field); return; } // the log was started again
    relief.from += csv.length; // plain ASCII: a character is a byte
    if (!addReliefRows(csv)) return;
    const pic = reliefPicture([...relief.cells.values()]);
    const bmp = document.createElement('canvas');
    bmp.width = bmp.height = pic.w;
    bmp.getContext('2d').putImageData(new ImageData(pic.px, pic.w, pic.w), 0, 0);
    if (relief.img && relief.img.skImg) relief.img.skImg.delete();
    relief.img = { ...pic, bmp, skImg: null };
  } catch { /* no link: asked again */ } finally {
    relief.busy = false;
    if (field === relief.field) relief.askAt = performance.now() + RELIEF_ASK_MS;
  }
}
let reliefSaid = '';
function showReliefLegend(shown) {
  const im = relief.img, k = isMetric() ? 1 : 3.28084;
  const said = !shown ? '' : im ? '+' + (im.span * k).toFixed(1) + (isMetric() ? ' m' : ' ft')
    : tr('No relief yet: turn on Record Relief and drive with an RTK fix');
  if (said === reliefSaid) return;
  reliefSaid = said;
  const box = document.getElementById('relief-legend');
  box.classList.toggle('show', shown);
  box.classList.toggle('none', !im);
  box.lastElementChild.textContent = said;
}
const reliefAsked = () => reliefOn && !!(scene && scene.hasField) && !!(originLat || originLon);
const reliefShown = () => !!relief.img && reliefAsked();
function drawReliefSk(canvas) {
  const shown = reliefAsked();
  if (shown) {
    if (relief.field !== scene.fieldName) clearRelief(scene.fieldName);
    if (!relief.busy && performance.now() >= relief.askAt) askRelief();
  }
  showReliefLegend(shown);
  const im = relief.img;
  if (!shown || !im) return;
  if (!im.skImg) im.skImg = CK.MakeImageFromCanvasImageSource(im.bmp);
  const m = RELIEF_CELL * im.k; // metres a pixel
  drawGroundPhotoSk(canvas, im.skImg, im.w, [m, 0, im.x * RELIEF_CELL - camE, 0, -m, im.y * RELIEF_CELL + im.w * m - camN, 0, 0, 1]);
}
