// AgOpenWeb
// Copyright (C) 2026 AgOpenWeb Contributors
// SPDX-License-Identifier: Apache-2.0
//
// The sharp photo of the place: INPE's CBERS-4A, 2 m a pixel, over Brazil and its neighbours, drawn
// over the region's 10 m map (js/map-layers.js). A photo is a GeoTIFF in blocks of about 1 km; the
// host hands over the blocks asked for and keeps them on disk (InpeImagery.cs).
const INPE_MIN_ZOOM = 0.35;  // px per metre; further out the region's map shows as much
const INPE_SAVE_KM = 5;      // each way, with Save Map Offline (~50 MB)
const INPE_KEPT_BLOCKS = 48; // unpacked, 1 MB each
const INPE_EMPTY = 4000;     // bytes; a packed block smaller than this is outside the photo
const inpeUrl = path => '/inpe/' + path;
let inpe = null;             // the photo shown
let inpeBusy = false, inpeRetryAt = 0, inpeLoading = 0;

// WGS84 degrees to UTM metres (the photos' own grid).
function toUtm(lat, lon, zone, south) {
  const a = 6378137, f = 1 / 298.257223563, k0 = 0.9996, e2 = f * (2 - f), ep = e2 / (1 - e2);
  const p = lat * Math.PI / 180, l = (lon - (zone * 6 - 183)) * Math.PI / 180;
  const s = Math.sin(p), c = Math.cos(p), t = Math.tan(p);
  const N = a / Math.sqrt(1 - e2 * s * s), T = t * t, C = ep * c * c, A = l * c;
  const M = a * ((1 - e2 / 4 - 3 * e2 * e2 / 64) * p - (3 * e2 / 8 + 3 * e2 * e2 / 32) * Math.sin(2 * p)
    + 15 * e2 * e2 / 256 * Math.sin(4 * p));
  return [500000 + k0 * N * (A + (1 - T + C) * A ** 3 / 6),
    k0 * (M + N * t * (A * A / 2 + (5 - T + 9 * C) * A ** 4 / 24)) + (south ? 1e7 : 0)];
}
// Photo pixel to map metres, by closing in from the middle of the screen.
function inpePxToEN(g, px, py) {
  const X = g.x0 + px * g.res, Y = g.y0 - py * g.res;
  let lat = enToLat(camN), lon = enToLon(camE);
  for (let i = 0; i < 6; i++) {
    const [x, y] = toUtm(lat, lon, g.zone, g.south);
    lat += (Y - y) / 110900; lon += (X - x) / (111320 * Math.cos(lat * Math.PI / 180));
  }
  return [lonToE(lon), latToN(lat)];
}
function inpeENToPx(g, e, n) {
  const [x, y] = toUtm(enToLat(n), enToLon(e), g.zone, g.south);
  return [(x - g.x0) / g.res, (g.y0 - y) / g.res];
}
function inpeBlockAt(g, e, n) {
  const [px, py] = inpeENToPx(g, e, n);
  if (px < 0 || py < 0 || px >= g.w || py >= g.h) return -1;
  const k = Math.floor(py / g.size) * g.cols + Math.floor(px / g.size);
  return g.lengths[k] > INPE_EMPTY ? k : -1;
}

async function inpeBytes(path) {
  const r = await fetch(inpeUrl(path));
  if (!r.ok) throw new Error('HTTP ' + r.status);
  return r.arrayBuffer();
}
// The photo's own description: its size, its place, and where each block lies in the file.
async function openInpe(path) {
  const read = (o, l) => inpeBytes(path + '.tif/' + o + '/' + l);
  const head = new DataView(await read(0, 65536));
  if (head.getUint16(0, true) !== 0x4949 || head.getUint16(2, true) !== 43) throw new Error('not a BigTIFF');
  const u64 = (d, o) => Number(d.getBigUint64(o, true));
  const at = u64(head, 8), n = u64(head, at), tags = {};
  for (let i = 0; i < n; i++) {
    const o = at + 8 + i * 20;
    tags[head.getUint16(o, true)] = { type: head.getUint16(o + 2, true), count: u64(head, o + 4), o: o + 12 };
  }
  const SIZE = { 3: 2, 4: 4, 12: 8, 16: 8 };
  const READ = { 3: (d, o) => d.getUint16(o, true), 4: (d, o) => d.getUint32(o, true), 12: (d, o) => d.getFloat64(o, true), 16: u64 };
  const values = async tag => {
    const t = tags[tag], size = SIZE[t.type], bytes = size * t.count;
    let d = head, o = t.o;
    if (bytes > 8) {
      o = u64(head, t.o);
      if (o + bytes > head.byteLength) { d = new DataView(await read(o, bytes)); o = 0; }
    }
    return Array.from({ length: t.count }, (_, i) => READ[t.type](d, o + i * size));
  };
  const one = async tag => (await values(tag))[0];
  if (await one(259) !== 8 || await one(277) !== 3 || (tags[317] && await one(317) !== 1)) throw new Error('packed another way');
  const keys = await values(34735), scale = await values(33550), tie = await values(33922), size = await one(322);
  let epsg = 0;
  for (let i = 4; i < keys.length; i += 4) if (keys[i] === 3072) epsg = keys[i + 3];
  if (epsg < 32601 || epsg > 32760) throw new Error('grid ' + epsg);
  const w = await one(256), h = await one(257);
  return { path, w, h, size, cols: Math.ceil(w / size), res: scale[0], x0: tie[3], y0: tie[4], zone: epsg % 100, south: epsg > 32700,
    offsets: await values(324), lengths: await values(325), blocks: new Map(), lut: null };
}
// The small copy of the whole photo tells the clouds around here (their share, 0 to 1), and the
// darkest tone, the woods, from which the colours are put right: INPE's come out pink.
async function judgeInpe(g) {
  const im = await createImageBitmap(new Blob([await inpeBytes(g.path + '.png')]));
  const cv = document.createElement('canvas'); cv.width = im.width; cv.height = im.height;
  const ctx = cv.getContext('2d', { willReadFrequently: true });
  ctx.drawImage(im, 0, 0);
  const k = im.width / g.w, [px, py] = inpeENToPx(g, camE, camN), r = 10000 / g.res * k;
  const near = ctx.getImageData(Math.round(px * k - r), Math.round(py * k - r), Math.round(2 * r), Math.round(2 * r)).data;
  let clouds = 0, seen = 0;
  for (let i = 0; i < near.length; i += 4) {
    if (near[i] + near[i + 1] + near[i + 2] === 0) continue;
    seen++;
    if (Math.min(near[i], near[i + 1], near[i + 2]) > 150) clouds++;
  }
  const all = ctx.getImageData(0, 0, im.width, im.height).data;
  const TONE = [46, 58, 34], GAIN = [0.95, 1.3, 0.95]; // the woods' colour, and the spread above it
  const lut = TONE.map((tone, c) => {
    const count = new Uint32Array(256); let total = 0;
    for (let i = 0; i < all.length; i += 4) if (all[i] + all[i + 1] + all[i + 2] > 0) { count[all[i + c]]++; total++; }
    let dark = 0;
    for (let sum = 0; dark < 255; dark++) if ((sum += count[dark]) > total * 0.03) break;
    return Uint8ClampedArray.from({ length: 256 }, (_, v) => tone + (v - dark) * GAIN[c]);
  });
  return { clouds: seen ? clouds / seen : 1, lut };
}
const inpeSkipped = () => { try { return JSON.parse(localStorage.getItem('inpeSkipped')) || []; } catch { return []; } };
// The newest photo of this place that is clear around here; else the clearest of them.
async function findInpe() {
  inpeBusy = true;
  try {
    const list = JSON.parse(new TextDecoder().decode(
      await inpeBytes('list/' + Math.round(enToLat(camN) * 10) + '/' + Math.round(enToLon(camE) * 10))));
    const skipped = inpeSkipped();
    const paths = list.features
      .map(f => (/v001\/(.+)\.tif$/.exec(f.assets.tci?.href) || [])[1])
      .filter(p => p && !skipped.includes(p))
      .sort((a, b) => b.split('_')[4].localeCompare(a.split('_')[4]));
    let best = null, failed = false;
    for (const path of paths) {
      try {
        const g = await openInpe(path);
        if (inpeBlockAt(g, camE, camN) < 0) continue; // this place is past the photo's edge
        Object.assign(g, await judgeInpe(g));
        if (!best || g.clouds < best.clouds) best = g;
        if (g.clouds < 0.002) break;
      } catch (e) { failed = true; console.warn('[inpe]', path, e.message); }
    }
    dropInpe();
    inpe = best;
    // None: outside Brazil, asked again after a while; a link that failed, sooner.
    inpeRetryAt = performance.now() + (failed ? 30000 : 600000);
  } catch { inpeRetryAt = performance.now() + 30000; }
  inpeBusy = false;
}
function dropInpe() {
  for (const b of inpe ? inpe.blocks.values() : []) if (b.skImg) b.skImg.delete();
  inpe = null;
}
// Another photo of the same place: this one has a cloud, or was taken before the harvest.
function nextInpe() {
  if (!inpe) return false;
  let skipped = [...inpeSkipped(), inpe.path];
  if (skipped.length > 12) skipped = []; // round again
  try { localStorage.setItem('inpeSkipped', JSON.stringify(skipped)); } catch { /* storage off */ }
  inpeRetryAt = 0;
  if (!inpeBusy) findInpe().then(() => {
    if (inpe) return;
    try { localStorage.removeItem('inpeSkipped'); } catch { /* storage off */ } // all seen: from the first
    inpeRetryAt = 0;
  });
  return true;
}
const inpeBlockPath = (g, k) => g.path + '.tif/' + g.offsets[k] + '/' + g.lengths[k];
async function loadInpeBlock(g, k, b) {
  b.busy = true; inpeLoading++;
  try {
    const packed = await inpeBytes(inpeBlockPath(g, k));
    const rgb = new Uint8Array(await new Response(new Blob([packed]).stream().pipeThrough(new DecompressionStream('deflate'))).arrayBuffer());
    const img = new ImageData(g.size, g.size), out = img.data, [R, G, B] = g.lut;
    for (let i = 0, o = 0; i < rgb.length; i += 3, o += 4) {
      if (rgb[i] + rgb[i + 1] + rgb[i + 2] === 0) continue; // outside the photo: left clear
      out[o] = R[rgb[i]]; out[o + 1] = G[rgb[i + 1]]; out[o + 2] = B[rgb[i + 2]]; out[o + 3] = 255;
    }
    const cv = document.createElement('canvas'); cv.width = cv.height = g.size;
    cv.getContext('2d').putImageData(img, 0, 0);
    b.bmp = cv;
  } catch { b.retryAt = performance.now() + 15000; }
  b.busy = false; inpeLoading--;
}
function inpeBlocksWithin(g, halfE, halfN) {
  const px = [], py = [], out = [];
  for (const e of [-halfE, halfE]) for (const n of [-halfN, halfN]) {
    const p = inpeENToPx(g, camE + e, camN + n);
    px.push(p[0]); py.push(p[1]);
  }
  const lo = v => Math.max(0, Math.floor(Math.min(...v) / g.size));
  for (let y = lo(py); y <= Math.max(...py) / g.size && y * g.size < g.h; y++)
    for (let x = lo(px); x <= Math.max(...px) / g.size && x < g.cols; x++)
      if (g.lengths[y * g.cols + x] > INPE_EMPTY) out.push([x, y]);
  return out;
}
// Draws the photo over the region's map; true once there is some of it on the screen.
function drawInpe(canvas) {
  if (pxPerM < INPE_MIN_ZOOM || typeof DecompressionStream !== 'function') return false;
  if ((!inpe || inpeBlockAt(inpe, camE, camN) < 0) && !inpeBusy && performance.now() >= inpeRetryAt) findInpe();
  const g = inpe;
  if (!g) return false;
  let halfW = vw / 2 / pxPerM, halfH = vh / 2 / pxPerM;
  if (pitch > 0) { halfW = Math.max(halfW, 1500); halfH = Math.max(halfH, 1500); } // towards the horizon
  if (mapRotation !== 0) halfW = halfH = Math.hypot(halfW, halfH);
  const [cx, cy] = inpeENToPx(g, camE, camN).map(v => v / g.size - 0.5);
  const blocks = inpeBlocksWithin(g, halfW, halfH)
    .sort((a, b) => Math.hypot(a[0] - cx, a[1] - cy) - Math.hypot(b[0] - cx, b[1] - cy)).slice(0, INPE_KEPT_BLOCKS);
  let drawn = false;
  for (const [x, y] of blocks) {
    const k = y * g.cols + x;
    let b = g.blocks.get(k);
    if (b) g.blocks.delete(k); // to the end: the last to be dropped
    else b = { bmp: null, skImg: null, busy: false, retryAt: 0 };
    g.blocks.set(k, b);
    if (!b.bmp) {
      if (!b.busy && inpeLoading < 4 && performance.now() >= b.retryAt) loadInpeBlock(g, k, b);
      continue;
    }
    drawInpeBlock(canvas, b, inpePxToEN(g, x * g.size, y * g.size), inpePxToEN(g, (x + 1) * g.size, y * g.size),
      inpePxToEN(g, x * g.size, (y + 1) * g.size), g.size);
    drawn = true;
  }
  for (const [k, b] of g.blocks) {
    if (g.blocks.size <= INPE_KEPT_BLOCKS) break;
    if (b.busy) continue;
    if (b.skImg) b.skImg.delete();
    g.blocks.delete(k);
  }
  return drawn;
}
// a, b, c: its top left, top right and bottom left on the map. A UTM block lies a little turned.
function drawInpeBlock(canvas, block, a, b, c, size) {
  if (under) {
    const [p, q, r] = [a, b, c].map(v => w2s(v[0], v[1])), k = dpr / size;
    under.setTransform((q[0] - p[0]) * k, (q[1] - p[1]) * k, (r[0] - p[0]) * k, (r[1] - p[1]) * k, p[0] * dpr, p[1] * dpr);
    under.drawImage(block.bmp, 0, 0, size + 0.5, size + 0.5); // over the seam
    return;
  }
  if (!block.skImg) block.skImg = CK.MakeImageFromCanvasImageSource(block.bmp);
  canvas.save();
  canvas.concat(perspM);
  const m = [(b[0] - a[0]) / size, (c[0] - a[0]) / size, a[0] - camE, (b[1] - a[1]) / size, (c[1] - a[1]) / size, a[1] - camN, 0, 0, 1];
  canvas.concat(m);
  // Tilted, a block can reach behind the camera, and Skia then loses most of it: such a block is
  // drawn in pieces, without those that are behind.
  const depth = (x, y) => perspM[12] * (m[0] * x + m[1] * y + m[2]) + perspM[13] * (m[3] * x + m[4] * y + m[5]) + perspM[15];
  const least = vh / pxPerM * 0.1;
  const piece = (x, y, s) => {
    const front = [depth(x, y), depth(x + s, y), depth(x, y + s), depth(x + s, y + s)].filter(d => d > least).length;
    if (!front) return;
    if (front < 4 && s > size / 64) {
      const h = s / 2;
      piece(x, y, h); piece(x + h, y, h); piece(x, y + h, h); piece(x + h, y + h, h);
      return;
    }
    if (front < 4) return;
    const box = CK.LTRBRect(x, y, x + s, y + s);
    canvas.drawImageRectOptions(block.skImg, box, box, CK.FilterMode.Linear, cpuMap ? CK.MipmapMode.None : CK.MipmapMode.Linear, null);
  };
  piece(0, 0, size);
  canvas.restore();
}
// What Save Map Offline adds for the photo shown.
const inpeSaveUrls = () => inpe
  ? inpeBlocksWithin(inpe, INPE_SAVE_KM * 1000, INPE_SAVE_KM * 1000).map(([x, y]) => inpeUrl(inpeBlockPath(inpe, y * inpe.cols + x))) : [];
