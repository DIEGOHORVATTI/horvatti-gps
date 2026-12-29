// SPDX-License-Identifier: Apache-2.0
// Draws the app's icons (wwwroot/icons/*.png) in one style: a rounded line on 24 x 24, one colour that carries the
// meaning. Green on, red off, amber by hand, grey not available. Run: node Tools/icones.mjs [name ...]
// Needs Google Chrome (it draws the SVGs). Shapes marked L come from Lucide (ISC, https://lucide.dev/license).
import fs from 'fs'; import os from 'os'; import path from 'path'; import { spawn } from 'child_process';
import { fileURLToPath } from 'url';

const N = '#eceff3', G = '#35d673', R = '#ff5c55', A = '#ffb22e', B = '#55acff', X = '#8d949f';
const p = (d, c = N, w = 2, more = '') => `<path d="${d}" stroke="${c}" stroke-width="${w}" ${more}/>`;
const tint = (d, c, o = 0.28) => `<path d="${d}" fill="${c}" fill-opacity="${o}" stroke="none"/>`;
const solid = (d, c) => `<path d="${d}" fill="${c}" stroke="${c}" stroke-width="1"/>`;
const dot = (x, y, r, c) => `<circle cx="${x}" cy="${y}" r="${r}" fill="${c}" stroke="none"/>`;
const ring = (x, y, r, c = N, w = 2, f = 'none') => `<circle cx="${x}" cy="${y}" r="${r}" stroke="${c}" stroke-width="${w}" fill="${f}" fill-opacity=".25"/>`;
const text = (s, x, y, size, c) => `<text x="${x}" y="${y}" text-anchor="middle" font-family="DejaVu Sans,Arial,sans-serif" font-weight="700" font-size="${size}" fill="${c}" stroke="none">${s}</text>`;
const dash = 'stroke-dasharray="2.2 3.2"';
const flip = s => `<g transform="matrix(-1 0 0 1 24 0)">${s}</g>`;

const wheel = (c, on) => ring(12, 12, 9.5, c, 2.4, on ? c : 'none') + dot(12, 12, 2.9, c) + p('M9.4 11.2 3 9.6M14.6 11.2 21 9.6M12 14.5V21', c, 2.4);
const trash = 'M19 6v14a2 2 0 0 1-2 2H7a2 2 0 0 1-2-2V6M3 6h18M8 6V4a2 2 0 0 1 2-2h4a2 2 0 0 1 2 2v2'; // L
const pencil = 'M21.174 6.812a1 1 0 0 0-3.986-3.987L3.842 16.174a2 2 0 0 0-.5.83l-1.321 4.352a.5.5 0 0 0 .623.622l4.353-1.32a2 2 0 0 0 .83-.497zM15 5l4 4'; // L
const gear = 'M9.671 4.136a2.34 2.34 0 0 1 4.659 0 2.34 2.34 0 0 0 3.319 1.915 2.34 2.34 0 0 1 2.33 4.033 2.34 2.34 0 0 0 0 3.831 2.34 2.34 0 0 1-2.33 4.033 2.34 2.34 0 0 0-3.319 1.915 2.34 2.34 0 0 1-4.659 0 2.34 2.34 0 0 0-3.32-1.915 2.34 2.34 0 0 1-2.33-4.033 2.34 2.34 0 0 0 0-3.831A2.34 2.34 0 0 1 6.35 6.051a2.34 2.34 0 0 0 3.319-1.915'; // L
const lockBody = 'M5 11h14a2 2 0 0 1 2 2v7a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-7a2 2 0 0 1 2-2z'; // L
const field = 'M3.5 20.5V9.5l7-6h10v17z';
const boom = p('M12 2v3.5M2.5 6h19') + p('M5 6v2.5M12 6v2.5M19 6v2.5');
const spray = 'M3.5 11h17l1.5 11H2z';
const sections = (on, c, l) => boom + (on ? solid(spray, c) + text(l, 12, 20.6, 10.5, '#14171b') : p(spray, c, 1.6, dash) + text(l, 12, 20.4, 9.5, c));
const cycle = p('M3.5 6.5 9 12l-5.5 5.5M10.5 6.5 16 12l-5.5 5.5', G, 2.4) + p('M20.5 3.5v17', A, 2.4);
const snap = p('M4 3v18', R, 2.4) + p('M21 12H8.5M13.5 7l-5 5 5 5', B, 2.4);
const uturn = c => p('M19 21V10.5a6 6 0 0 0-12 0V17M2.5 12.8 7 17.3l4.5-4.5', c, 2.8);
const skip = (c, mid) => p('M4.5 21v-9.5a7.5 7.5 0 0 1 15 0V20M15.8 16.8l3.7 3.7 3.7-3.7', c, 2.3) + mid;
const wave = (x, c, w = 2.2) => p(`M${x} 2.5c0 3.5 4 4.5 4 9.5s-4 6-4 9.5`, c, w);
const ab = (line, plus = '') => line + dot(12, 20, 2.4, A) + text('A', 5.5, 22, 9, A) + plus;
const len = (l, c, s) => text(l, 8, 17.5, 16, c) + p(s === '+' ? 'M19 8v8M15 12h8' : 'M15 12h8', N, 2.4);
const iso = c => text('ISO', 12, 9.5, 9.5, N) + p('M5 13h14a2 2 0 0 1 2 2v5a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-5a2 2 0 0 1 2-2z', c) + dot(8, 17.5, 1.5, c) + dot(12, 17.5, 1.5, c) + dot(16, 17.5, 1.5, c);

// ---- shapes for the settings pages' icons and drawings
const at = (x, y, k, s, rot = 0) => `<g transform="translate(${x} ${y})${rot ? ` rotate(${rot})` : ''} scale(${k})">${s}</g>`;
const wide = (w, h, s) => ({ w, h, s });
let masks = 0;
// A picture with a small sign in the lower right corner, the picture cut away round it.
const badge = (main, sign, k = 0.52) => { const id = 'k' + masks++, r = 24 * k / 2; return `<mask id="${id}"><rect width="24" height="24" fill="#fff"/><circle cx="${23.5 - r}" cy="${23.5 - r}" r="${r + 1}" fill="#000"/></mask><g mask="url(#${id})">${main}</g>${at(23.5 - 2 * r, 23.5 - 2 * r, k, sign)}`; };
const folder = 'M20 20a2 2 0 0 0 2-2V8a2 2 0 0 0-2-2h-7.9a2 2 0 0 1-1.69-.9L9.6 3.9A2 2 0 0 0 7.93 3H4a2 2 0 0 0-2 2v13a2 2 0 0 0 2 2z'; // L
const inFolder = s => tint(folder, A, .22) + p(folder, A) + s;
const file = (t, c) => p('M14 2H6a2 2 0 0 0-2 2v16a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V8zM14 2v6h6') + text(t, 12, 18, 6.2, c); // L
const speaker = p('M11 4.702a.705.705 0 0 0-1.203-.498L6.413 7.587A1.4 1.4 0 0 1 5.416 8H3a1 1 0 0 0-1 1v6a1 1 0 0 0 1 1h2.416a1.4 1.4 0 0 1 .997.413l3.383 3.384A.705.705 0 0 0 11 19.298zM16 9a5 5 0 0 1 0 6M19.4 5.5a10 10 0 0 1 0 13', A, 3); // L
const gauge = (c, z = R) => p('M3.34 19a10 10 0 1 1 17.32 0', c, 2.2) + p('M19.6 8.3A10 10 0 0 1 20.66 19', z, 2.8) + p('m12 14 4-4', N, 2.2) + dot(12, 14, 1.8, N); // L
const clock = c => ring(12, 12, 9, c, 2.4) + p('M12 7v5l3.5 2', c, 2.4);
const drop = c => solid('M12 3c4 5 6.5 7.5 6.5 11.5a6.5 6.5 0 0 1-13 0C5.5 10.5 8 8 12 3z', c);
const swap = p('M4 19.5h16M6.5 17 4 19.5 6.5 22M17.5 17l2.5 2.5-2.5 2.5', B, 2.2);
const cross = p('M7 7l10 10M17 7 7 17', R, 4), plus = p('M12 5v14M5 12h14', G, 4), check = p('M5 12.5l5 5 9.5-10.5', G, 4);
const omega = (c = B, w = 2.2) => p('M9.5 22v-5c0-2.5-3.5-3.5-3.5-7.5a6 6 0 0 1 12 0c0 4-3.5 5-3.5 7.5v5', c, w);
const line3 = p('M3 17 7.5 8l8-3.5', N, 1.8) + dot(3, 17, 2, B) + dot(7.5, 8, 2, B) + dot(15.5, 4.5, 2, B);

// Vehicles from the side, heading right, wheels on y 24; x is the rear axle. Lines 1.3.
const V = 1.3, tyre = (x, r) => ring(x, 24 - r, r, N, 1.7) + dot(x, 24 - r, r * .32, N);
const tractor = x => tyre(x, 6.5) + tyre(x + 15.5, 4.5) + p(`M${x - 6} 9.5l2-1.5 1-5.5h9l2.5 6.5h8.5a2 2 0 0 1 2 2V15M${x + 6.8} 17.5h3.8M${x - 3} 8h11.5M${x + 11.5} 9V4.5`, N, V);
const articulated = x => tyre(x, 5.8) + tyre(x + 17, 5.8) + p(`M${x - 6} 11.5h10.5v5.5M${x + 6} 18.5h5M${x + 6} 11V3.5h8l1.5 7h6a2 2 0 0 1 2 2V16M${x + 6} 10.5h9.5`, N, V) + dot(x + 8.5, 18.5, 1.7, A);
const harvester = x => tyre(x, 4) + tyre(x + 14, 6) + p(`M${x - 5.5} 7h16v9.5M${x - 5.5} 7v7l3 1.5M${x + 4.3} 18.5h3.5M${x - 1} 7l-1.5-4h12L${x + 9.5} 7M${x + 11.5} 11.5V5h5.5l1.5 6.5zM${x + 20.3} 17l5 4.5h7`, N, V) + ring(x + 28.5, 16.5, 3.3, G, V) + p(`M${x + 25.2} 16.5h6.6M${x + 28.5} 13.2v6.6`, G, 1);
// Tools, x is the point the tractor holds them by (the lower link pins, the drawbar pin).
const seeder = x => p(`M${x} 18h-3.5M${x - 2} 18V9`, R, V + .3) + tint(`M${x - 11.5} 5h9l-2 7h-5z`, A, .35) + p(`M${x - 11.5} 5h9l-2 7h-5zM${x - 7} 12v5`, A, V) + ring(x - 7, 20.5, 3.3, R, 1.6);
const mower = x => p(`M${x} 18h3.5M${x + 2} 18V10l7 2v5`, R, V + .3) + tint(`M${x + 3.5} 17.5h11V23h-11z`, G, .35) + p(`M${x + 3.5} 17.5h11V23h-11z`, G, V);
const sprayer = x => p(`M${x} 18.5h-14`, R, 1.7) + tint(`M${x - 20} 7h11a4 4 0 0 1 4 4v7.5h-15z`, G, .3) + p(`M${x - 20} 18V7h11a4 4 0 0 1 4 4v7.5`, G, V) + p(`M${x - 20} 9h-4V3l19 1.5M${x - 24} 6l19-1`, R, 1.1) + tyre(x - 14.5, 5.5);
const cart = x => p(`M${x} 18.5h-14`, R, 1.7) + tint(`M${x - 15.5} 6h12l-3 9h-6z`, G, .3) + p(`M${x - 15.5} 6h12l-3 9h-6z`, G, V) + tyre(x - 13, 4.5);
const cultivator = x => p(`M${x} 18.5h-4l-2-4h-13l-1.5 5`, R, 1.7) + p(`M${x - 8} 14.5c-2 3-2 6 .5 8.5M${x - 12.5} 14.5c-2 3-2 6 .5 8.5M${x - 17} 14.5c-2 3-2 6 .5 8.5`, N, V) + ring(x - 21, 21, 2.6, N, 1.6);
// Measures: from x1 to x2 at height y, with lines up (or down) to what is measured.
const heads = (x1, x2, y) => p(`M${x1 + .4} ${y}H${x2 - .4}M${x1 + 1.9} ${y - 1.4}L${x1 + .4} ${y}l1.5 1.4M${x2 - 1.9} ${y - 1.4}L${x2 - .4} ${y}l-1.5 1.4`, A, 1.2);
const across = (x1, y1, x2, y2, y) => p(`M${x1} ${y1}V${y + (y > y1 ? 1 : -1)}M${x2} ${y2}V${y + (y > y2 ? 1 : -1)}`, B, 1) + heads(x1, x2, y);
const upright = (y1, x1, y2, x2, x) => p(`M${x1} ${y1}H${x + 1}M${x2} ${y2}H${x + 1}`, B, 1) + `<g transform="translate(${x} 0) rotate(90)">${heads(y1, y2, 0)}</g>`;
const antenna = (x, y) => dot(x, y, 1.5, R) + p(`M${x} ${y}v1.8`, R, 1.2);
// Vehicles from above, heading up, 0 0 is the rear axle.
const box = (x, y, w, h, r, c = N, k = V, f = 'none') => `<rect x="${x}" y="${y}" width="${w}" height="${h}" rx="${r}" stroke="${c}" stroke-width="${k}" fill="${f}" fill-opacity=".9"/>`;
const wheels = (y, w, h, x) => box(-x - w / 2, y - h / 2, w, h, 1, N, V, '#5c636e') + box(x - w / 2, y - h / 2, w, h, 1, N, V, '#5c636e');
const topTractor = p('M-6 0H6M-5 -11H5', N, V) + wheels(0, 3, 8.5, 6) + wheels(-11, 2.2, 5, 5.2) + box(-2.2, -15, 4.4, 11, 1.4, N, V, '#2b3038') + box(-3.4, -5.5, 6.8, 8.5, 1.6, N, V, '#2b3038');
const topArticulated = p('M-6 0H6M-6 -12H6', N, V) + wheels(0, 3, 6.5, 6) + wheels(-12, 3, 6.5, 6) + box(-2.6, -3, 5.2, 6, 1, N, V, '#2b3038') + box(-3.2, -17, 6.4, 10.5, 1.6, N, V, '#2b3038') + dot(0, -4.8, 1.3, A);
const topHarvester = p('M-5 0H5M-6 -10H6', N, V) + wheels(0, 2, 4.5, 5) + wheels(-10, 3, 6.5, 6.5) + box(-4, -13, 8, 17, 1.4, N, V, '#2b3038') + box(-2.6, -13, 5.2, 3.5, .8) + box(-9.5, -19, 19, 3.2, .8, G, V, '#2b3038') + p('M0 -15.5V-13', N, V);
const axles = (v, y) => wide(36, 26, at(20, 20, .95, v) + p(`M7 ${20 + y * .95}h6M7 20h6`, B, 1) + `<g transform="translate(9 0) rotate(90)">${heads(20 + y * .95, 20, 0)}</g>`);
const track = (v, x, y = 0) => wide(36, 24, at(18, 18.5 - y * .4, .82, v) + across(18 - x * .82, 18.5 + y * .42, 18 + x * .82, 18.5 + y * .42, 22.7));
const offset = (v, y) => wide(36, 26, at(18, 20, .95, v) + p('M18 1.5V23', B, 1, 'stroke-dasharray="1.5 1.5"') + dot(18, 20 + y * .95, 1.8, R) + p(`M10 ${20 + y * .95}h5.5M12 ${18.5 + y * .95}l-2 1.5 2 1.5M26 ${20 + y * .95}h-5.5M24 ${18.5 + y * .95}l2 1.5-2 1.5`, A, 1.5));
const boomTop = (x1, x2, y, c) => p(`M${x1} ${y}H${x2}`, c, 2.4);
const area = (x, y, w, h, o = .3) => `<rect x="${x}" y="${y}" width="${w}" height="${h}" fill="${B}" fill-opacity="${o}" stroke="none"/>`;
const ahead = (worked, edge, tool, c, x1, x2) => wide(36, 24, worked + p(`M${edge} 7v15`, B, 1.3, 'stroke-dasharray="2 1.6"') + p(`M${tool + 5} 14.5H${tool}`, N, V) + at(tool + 5, 14.5, .7, topTractor, 90) + p(`M${tool} 8.5v12`, c, 2.6) + across(x1, 7.5, x2, 7.5, 4.5) + at((x1 + x2) / 2 - 11.5, 0, .36, clock(A)));
const pivot = (wheelX, toolX) => wide(36, 24, p(`M26 10H${Math.min(wheelX, toolX)}`, N, V) + at(27, 10, .72, topTractor, 90) + p(`M${wheelX} 6v8`, N, V) + box(wheelX - 2, 4, 4, 2.4, .8, N, V, '#5c636e') + box(wheelX - 2, 13.6, 4, 2.4, .8, N, V, '#5c636e') + p(`M${toolX} 2.5v15`, R, 2.6) + across(Math.min(wheelX, toolX), 18, Math.max(wheelX, toolX), 18, 21));
const switchAt = (x, open) => p(`M${x} 13h2M${x + 11} 13h2`, N, 1.8) + dot(x + 2.5, 13, 1.5, N) + dot(x + 10.5, 13, 1.5, N) + p(open ? `M${x + 2.5} 13l7-6.5` : `M${x + 2.5} 13h8`, open ? R : G, 2);
const lamp = (x, on) => `<circle cx="${x}" cy="8.5" r="4" stroke="${on ? A : X}" stroke-width="1.6" fill="${on ? A : 'none'}" fill-opacity=".6"/>` + p(`M${x - 1.5} 15h3M${x - 1} 17h2`, on ? A : X, 1.4);
const switches = closedIsOn => wide(47, 18, switchAt(1, true) + lamp(19.5, !closedIsOn) + switchAt(25, false) + lamp(41, closedIsOn));
const lift = c => { const up = c === 'up'; return wide(28, 24, at(9, 0, .42, clock(A)) + p(up ? 'M3 21V8M.8 10.5 3 8l2.2 2.5' : 'M3 8v13M.8 18.5 3 21l2.2-2.5', B, 1.8) + at(0, up ? -3 : 0, 1, p('M21 18h-4l-1.5-2H8M9.5 16c-1.5 2-1 4.5.5 6M14 16c-1.5 2-1 4.5.5 6', R, 1.5)) + ring(25, 17, 6, N, 1.7) + dot(25, 17, 1.9, N)); };

const ICONS = {
  // left bar
  fileMenu: p('M3.5 6h17M3.5 12h17M3.5 18h17', N, 2.4),
  NavigationSettings: p('M4 3h16a2 2 0 0 1 2 2v10a2 2 0 0 1-2 2H4a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2zM8 21h8M12 17v4') + p('M6.5 11.5l3-3 3 2.5 5-4.5', B), // L
  SpecialFunctions: p('M14.7 6.3a1 1 0 0 0 0 1.4l1.6 1.6a1 1 0 0 0 1.4 0l3.106-3.105c.32-.322.863-.22.983.218a6 6 0 0 1-8.259 7.057l-7.91 7.91a1 1 0 0 1-2.999-3l7.91-7.91a6 6 0 0 1 7.057-8.259c.438.12.54.662.219.984z'), // L
  Settings48: p(gear) + ring(12, 12, 3, B), // L
  AutoSteerConf: `<mask id="m"><rect width="24" height="24" fill="#fff"/><circle cx="18" cy="18" r="6.8" fill="#000"/></mask><g mask="url(#m)"><g transform="translate(-1.5 -1.5)">${wheel(N)}</g></g><g transform="translate(12.3 12.3) scale(.475)">${p(gear, B, 4)}${ring(12, 12, 3, B, 4)}</g>`,
  JobActive: tint('M14 9.536V7a4 4 0 0 1 4-4h1.5a.5.5 0 0 1 .5.5V5a4 4 0 0 1-4 4zM4 9a5 5 0 0 1 8 4 5 5 0 0 1-8-4', G) + p('M14 9.536V7a4 4 0 0 1 4-4h1.5a.5.5 0 0 1 .5.5V5a4 4 0 0 1-4 4 4 4 0 0 0-4 4c0 2 1 3 1 5a5 5 0 0 1-1 3M4 9a5 5 0 0 1 8 4 5 5 0 0 1-8-4', G) + p('M4 21h16'), // L
  FieldTools: p('M13 7 8.7 2.7a2.41 2.41 0 0 0-3.4 0L2.7 5.3a2.41 2.41 0 0 0 0 3.4L7 13M8 6l2-2M18 16l2-2M17 11l4.3 4.3c.94.94.94 2.46 0 3.4l-2.6 2.6c-.94.94-2.46.94-3.4 0L11 17') + p(pencil, A), // L
  // bottom bar
  YouSkipOff: skip(X, p('M12 21v-7', X, 2, dash)),
  YouSkipOn: skip(G, p('M12 21v-7', N, 2, dash)),
  YouSkipWorkedTracks: skip(G, p('M9.5 13.5l5 5M14.5 13.5l-5 5', A, 2.2)),
  SectionMapping: tint('M4 2h12a2 2 0 0 1 2 2v2a2 2 0 0 1-2 2H4a2 2 0 0 1-2-2V4a2 2 0 0 1 2-2z', G, .4) + p('M4 2h12a2 2 0 0 1 2 2v2a2 2 0 0 1-2 2H4a2 2 0 0 1-2-2V4a2 2 0 0 1 2-2z', G) + p('M10 16v-2a2 2 0 0 1 2-2h8a2 2 0 0 0 2-2V7a2 2 0 0 0-2-2h-2M9 16h2a1 1 0 0 1 1 1v4a1 1 0 0 1-1 1H9a1 1 0 0 1-1-1v-4a1 1 0 0 1 1-1z'), // L
  ResetTool: p('M6.2 8.5a6 6 0 1 1 .6 4.4M5.5 3.5v5h5', B, 2.2) + p('M12 16.5v3.5M3.5 20h17') + p('M6 20v2M18 20v2'),
  HeadlandOn: tint(field, A, .3) + p(field, A) + p('M8 16.5v-5l4-3.5h4.5v8.5z', N),
  HeadlandOff: p(field, X) + p('M8 16.5v-5l4-3.5h4.5v8.5z', X, 1.8, dash),
  HeadlandSectionOn: p('M2.5 8.5h19', A) + p('M5.5 21v-8M12 21v-8M18.5 21v-8', G, 3.2) + p('M2.5 3h19', N),
  HeadlandSectionOff: p('M2.5 8.5h19', X, 1.8, dash) + p('M5.5 21V6.5M12 21V6.5M18.5 21V6.5', X, 3.2) + p('M2.5 3h19', N),
  FlagRed: tint('M4 4a6 6 0 0 1 4-2c3 0 5 2 7.3 2q2 0 3.1-.8A1 1 0 0 1 20 4v10a6 6 0 0 1-4 2c-3 0-5-2-8-2a6 6 0 0 0-4 1.5z', R, .55) + p('M4 15.5V4a6 6 0 0 1 4-2c3 0 5 2 7.3 2q2 0 3.1-.8A1 1 0 0 1 20 4v10a1 1 0 0 1-.4.8A6 6 0 0 1 16 16c-3 0-5-2-8-2a6 6 0 0 0-4 1.528', R) + p('M4 22V4'), // L
  SnapLeft: snap, SnapRight: flip(snap),
  SnapLeftHalf: tint('M4 3h8v18H4z', B, .4) + snap, SnapRightHalf: flip(tint('M4 3h8v18H4z', B, .4) + snap),
  SnapToPivot: p('M12 3v18', R, 2.4) + p('M1.5 12h6.5M5 8.5 8.5 12 5 15.5M22.5 12H16M19 8.5 15.5 12l3.5 3.5', B, 2.2),
  TramOff: p(field, X) + p('M10 17V9.5M15 17V7.5', X, 1.8, dash),
  TramAll: p(field, G) + p('M10 17V9.5M15 17V7.5', G, 2.2),
  TramLines: p('M4.5 21V3M8.5 21V3M15.5 21V3M19.5 21V3', G, 2.2),
  TramOuter: tint(field, G, .2) + p(field, G, 2.4),
  TramMulti: p(field, G) + p('M12.5 9v7M9 12.5h7', N, 2.2),
  TrackOn: ring(12, 12, 8.5, G, 2.2) + p('M12 1v3.5M12 19.5V23', G, 2.2) + solid('M12 7l3.5 9-3.5-2-3.5 2z', B),
  ABTracks: p('M13 5h8M13 12h8M13 19h8') + p('m3 17 2 2 4-4M3 6l2 2 4-4', B), // L
  ABTrackAPlus: ab(p('M12 18V3.5M8 7.5l4-4 4 4'), p('M19 15v6M16 18h6', G, 2.2)),
  ABTrackAB: ab(p('M12 19V4')) + dot(12, 4, 2.4, B) + text('B', 18.5, 9, 9, B),
  ABTrackCurve: ab(p('M12 19c0-5-4.5-4-4.5-8S12 8.5 12 4')) + dot(12, 4, 2.4, B) + text('B', 18.5, 9, 9, B),
  ABSnapNudgeMenu: p('M12 3v18', N, 2, dash) + p('M9 12H2M5.5 8.5 2 12l3.5 3.5M15 12h7M18.5 8.5 22 12l-3.5 3.5', B, 2.3),
  ABSnapNudgeMenuRef: p('M12 3v18', N, 2.2) + p('M9 12H2M5.5 8.5 2 12l3.5 3.5M15 12h7M18.5 8.5 22 12l-3.5 3.5', R, 2.3),
  ABSwapPoints: text('A', 5.5, 10, 10, A) + text('B', 18.5, 21.5, 10, B) + p('M12.5 5H20v4.5M17 7l3 3 2.8-2.8M11.5 19H4v-4.5M7 17l-3-3-2.8 2.8', N, 1.9),
  ABSmooth: p('M2.5 19 7 12l3 4 4-10 3 4 4.5-6', X, 1.7, dash) + p('M2.5 20.5C10 20.5 11 6 21.5 5', G, 2.6),
  TrashContourRef: p(trash, R) + p('M12 9.5c0 2 2 2 2 4.2s-2 2.2-2 4.3', G),
  APlusPlusA: len('A', A, '+'), APlusMinusA: len('A', A, '-'), APlusPlusB: len('B', B, '+'), APlusMinusB: len('B', B, '-'),
  ABDraw: p(pencil, A) + p('M13 21h8', B, 2.2) + dot(21, 21, 1.8, B),
  // right bar
  ContourOff: wave(6, X) + wave(14, X), ContourOn: wave(6, N) + wave(14, G, 3),
  ColorLocked: tint(lockBody, A, .35) + p(lockBody, A) + p('M7 11V7a5 5 0 0 1 10 0v4', A) + dot(12, 16.5, 1.6, A), // L
  ColorUnlocked: p(lockBody, X) + p('M7 11V7a5 5 0 0 1 9.9-1', X) + dot(12, 16.5, 1.6, X), // L
  ABLineCycle: cycle, ABLineCycleBk: flip(cycle),
  AutoTrack: p('M3 12a9 9 0 0 1 9-9 9.75 9.75 0 0 1 6.74 2.74L21 8M21 3v5h-5M21 12a9 9 0 0 1-9 9 9.75 9.75 0 0 1-6.74-2.74L3 16M8 16H3v5', G) + text('A', 12, 15.5, 9.5, N), // L
  AutoTrackOff: p('M3 12a9 9 0 0 1 9-9 9.75 9.75 0 0 1 6.74 2.74L21 8M21 3v5h-5M21 12a9 9 0 0 1-9 9 9.75 9.75 0 0 1-6.74-2.74L3 16M8 16H3v5', X) + text('A', 12, 15.5, 9.5, X), // L
  ManualOff: sections(false, A, 'M'), ManualOn: sections(true, A, 'M'),
  SectionMasterOff: sections(false, G, 'A'), SectionMasterOn: sections(true, G, 'A'),
  IsobusSectionControlOn: iso(G), IsobusSectionControlOff: iso(R), IsobusSectionControlIdle: iso(X),
  YouTurnNo: uturn(R), YouTurnYes: uturn(G),
  AutoSteerGray: wheel(X), AutoSteerOff: wheel(R), AutoSteerOn: wheel(G, true),
  // menus, fields, boundary, tracks
  AgShare: p('M20 10c0 4.993-5.539 10.193-7.399 11.799a1 1 0 0 1-1.202 0C9.539 20.193 4 14.993 4 10a8 8 0 0 1 16 0', G) + p('M9.5 13V7M7.8 8.7 9.5 7l1.7 1.7M14.5 7v6M12.8 11.3l1.7 1.7 1.7-1.7', N, 1.8), // L
  Boundary: tint(field, R, .16) + p(field, R, 2.2, dash),
  BoundaryByMap: badge(p('M14.106 5.553a2 2 0 0 0 1.788 0l3.659-1.83A1 1 0 0 1 21 4.619v12.764a1 1 0 0 1-.553.894l-4.553 2.277a2 2 0 0 1-1.788 0l-4.212-2.106a2 2 0 0 0-1.788 0l-3.659 1.83A1 1 0 0 1 3 19.381V6.618a1 1 0 0 1 .553-.894l4.553-2.277a2 2 0 0 1 1.788 0zM15 5.764v15M9 3.236v15'), solid('M20 9c0 5-8 13-8 13S4 14 4 9a8 8 0 0 1 16 0', G) + dot(12, 9, 3, '#14171b')), // L
  RoundObstacle: badge(ring(10.5, 10.5, 7, R, 2.2) + dot(10.5, 10.5, 1.8, N), plus),
  BoundaryFromTracks: badge(p(field, R, 2.2, dash), plus),
  BoundaryLeft: p('M3.5 2.5v19', R, 3) + at(14.5, 17, .95, topTractor), BoundaryRight: p('M20.5 2.5v19', R, 3) + at(9.5, 17, .95, topTractor),
  BoundaryRecordPivot: at(9, 14, .82, topTractor) + p('M2 21.5h14', R, 2.6) + p('M23 14h-5.5M19.5 11.5 17 14l2.5 2.5', A, 2.2),
  BoundaryRecordTool: at(9, 14, .82, topTractor) + p('M2 21.5h14', R, 2.6) + p('M23.2 20.5h-4M21 18l-2.5 2.5L21 23', A, 2.2),
  BoundaryLoadFromGE: file('KML', B), ISOXML: file('XML', A),
  BoundaryRecord: ring(12, 12, 9.5, N, 2.2) + dot(12, 12, 5, R), RecPathRecord: ring(12, 12, 9.5, N, 2.2) + dot(12, 12, 5, R),
  boundaryPause: ring(12, 12, 9.5, N, 2.2) + p('M9.5 8.5v7M14.5 8.5v7', B, 2.8),
  RecPathPlay: ring(12, 12, 9.5, G, 2.2, G) + solid('M10 8l6.5 4-6.5 4z', G),
  RecPathStop: ring(12, 12, 9.5, R, 2.2, R) + solid('M9 9h6v6H9z', R),
  BoundarySectionControlOnOff: boom + tint(spray, G, .3) + p(spray, G, 1.6) + dot(12, 16.5, 3, R),
  Cancel64: ring(12, 12, 9.5, R, 2.2, R) + p('M8.5 8.5l7 7M15.5 8.5l-7 7', R, 2.6),
  OK64: ring(12, 12, 9.5, G, 2.2, G) + p('M7.5 12.5l3 3 6-6.5', G, 2.6), ToolAcceptChange: ring(12, 12, 9.5, G, 2.2, G) + p('M7.5 12.5l3 3 6-6.5', G, 2.6),
  Trash: p(trash, R) + p('M10 11v6M14 11v6', R), // L
  FileOpen: inFolder(''), FileNew: inFolder(p('M12 9.5v7M8.5 13h7', N, 2.2)), FileClose: inFolder(p('M9.5 10.5l5 5M14.5 10.5l-5 5', R, 2.4)),
  FileExisting: inFolder(at(5, 6.5, .58, p('M14 9.536V7a4 4 0 0 1 4-4h1.5a.5.5 0 0 1 .5.5V5a4 4 0 0 1-4 4 4 4 0 0 0-4 4c0 2 1 3 1 5v2M4 9a5 5 0 0 1 8 4 5 5 0 0 1-8-4', G, 3))),
  FilePrevious: inFolder(p('M8.8 11.5a3.8 3.8 0 1 1-.4 3M8.3 8.8v3h3', N, 1.9)),
  FileEditName: p('M12 3H5a2 2 0 0 0-2 2v14a2 2 0 0 0 2 2h14a2 2 0 0 0 2-2v-7') + p('M18.375 2.625a1 1 0 0 1 3 3l-9.013 9.014a2 2 0 0 1-.853.505l-2.873.84a.5.5 0 0 1-.62-.62l.84-2.873a2 2 0 0 1 .506-.852z', A), // L
  FileSave: p('M12 3v12M7 10l5 5 5-5', G, 2.4) + p('M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4'), // L
  GoogleEarth: ring(12, 12, 9.5, B) + p('M12 2.5c-6 6-6 13 0 19 6-6 6-13 0-19M2.5 12h19', B), // L
  PointAdd: badge(line3, plus, .5), PointDelete: badge(line3, cross, .5),
  RecPath: p('M5 19.5c0-7 14-5 14-11.5', N, 2.4, dash) + dot(5, 19.5, 2.6, R) + p('M15.5 7.5 19 4l3 3.7', B, 2.4),
  RecPathResumeStart: p('M20 3.5c0 7-13 4-13 11', X, 2, dash) + p('M7 14.5V21M4.5 18.5 7 21l2.5-2.5', G, 2.4) + ring(17, 18, 3.2, A, 2.2),
  LineTune: p('M18 3v18') + p('M6 21v-5c0-5 12-4 12-9V3', B) + p('M3 6h7M7.5 3.5 10 6 7.5 8.5'),
  Chart: p('M3 3v16a2 2 0 0 0 2 2h16') + p('M6.5 15c2.5-9 5-9 7 -3.5s4 4.5 7-4', B, 2.2),
  Reset_Default: p('M3 12a9 9 0 1 0 9-9 9.75 9.75 0 0 0-6.74 2.74L3 8M3 3v5h5', B, 2.2) + dot(12, 12, 2.4, N), // L
  SteerDriveOff: at(0, 0, 1, p('m10 11 11 .9a1 1 0 0 1 .8 1.1l-.665 4.158a1 1 0 0 1-.988.842H20M16 18h-5M18 5a1 1 0 0 0-1 1v5.573M3 4h8.129a1 1 0 0 1 .99.863L13 11.246M4 11V4M8 10.1V4', R)) + ring(18, 18, 2, R) + ring(7, 15, 5, R), // L
  SteerDriveOn: at(0, 0, 1, p('m10 11 11 .9a1 1 0 0 1 .8 1.1l-.665 4.158a1 1 0 0 1-.988.842H20M16 18h-5M18 5a1 1 0 0 0-1 1v5.573M3 4h8.129a1 1 0 0 1 .99.863L13 11.246M4 11V4M8 10.1V4', G)) + ring(18, 18, 2, G) + ring(7, 15, 5, G), // L
  // screen and alerts
  Con_UTurnMenu: uturn(B),
  ConD_AutoDayNight: ring(8, 8, 3.2, A, 2) + p('M8 1.5v.5M1.5 8H2M3.4 3.4l.4.4M12.6 3.4l-.4.4M3.4 12.6l.4-.4', A, 2) + at(9.5, 9.5, .6, p('M12 3a6 6 0 0 0 9 9 9 9 0 1 1-9-9z', B, 3.4)), // L
  ConD_Relief: tint('m8 3 4 8 5-5 5 15H2z', G) + p('m8 3 4 8 5-5 5 15H2z', G), ConD_ReliefRecord: badge(p('m8 3 4 8 5-5 5 15H2z'), dot(12, 12, 9, R)), // L
  ConD_ExtraGuides: p('M12 3v18', G, 2.6) + p('M8 3 5 21M16 3l3 18', N, 1.8), ConD_Grid: p('M4 3h16a1 1 0 0 1 1 1v16a1 1 0 0 1-1 1H4a1 1 0 0 1-1-1V4a1 1 0 0 1 1-1zM3 9h18M3 15h18M9 3v18M15 3v18', N, 1.9), // L
  ConD_FloorTexture: tint('M3 3h18v18H3z', A, .2) + p('M4 3h16a1 1 0 0 1 1 1v16a1 1 0 0 1-1 1H4a1 1 0 0 1-1-1V4a1 1 0 0 1 1-1z') + [[8, 8], [14, 7], [17, 11], [11, 12], [7, 15], [15, 16.5]].map(([x, y]) => dot(x, y, 1.3, A)).join(''),
  ConD_HeadlandDistance: p('M21 3v18', R, 2.2, dash) + solid('M9 12l-6.5 3.5L4 12 2.5 8.5z', B) + p('M11.5 12H18M15.8 9.5 18.3 12l-2.5 2.5', A, 2),
  ConD_LightBar: [[2, G], [6.5, G], [11, A], [15.5, R], [20, R]].map(([x, c]) => solid(`M${x - .9} 9.5h2.6v5h-2.6z`, c)).join(''),
  ConD_SteerBarBar: p('M2 5h20M5 2 2 5l3 3M19 2l3 3-3 3', A, 2.2) + at(5, 9.8, .58, wheel(N)),
  ConD_SvennArrow: solid('M9 12l-7 5.5v-11z', G) + p('M13.5 5.5 20 12l-6.5 6.5', A, 2.8),
  ConD_RollHelper: wide(24, 32, p('M3 3l10 5', R, 2) + text('−', 4, 11.5, 8, R) + at(16.5, 1.5, .32, cross) + at(12, 16.5, 1, box(-3, -6, 6, 5, 1) + box(-4, -1, 8, 4.5, 1) + box(-7, -1.5, 3, 6.5, 1, N, V, '#5c636e') + box(4, -1.5, 3, 6.5, 1, N, V, '#5c636e'), 24) + p('M3 24.5l10 5', G, 2) + text('+', 4, 32, 8, G) + at(16.5, 23.5, .32, check)),
  ConDa_InvertRoll: p('M3 9.5 14 4', A, 2.4) + dot(8.5, 6.8, 2, A) + p('M3 14.5 14 20', B, 2.4) + dot(8.5, 17.3, 2, B) + p('M19.5 5v13M16.8 15.5l2.7 2.7 2.7-2.7', N, 2.2),
  ConF_HydLiftSound: badge(p('M3 3h16M3 21h16M11 6.5v11M8 9l3-3 3 3M8 15l3 3 3-3', G, 2.2), speaker, .56),
  ConF_SoundSections: badge(boom + tint(spray, G, .4) + p(spray, G, 1.8), speaker, .56),
  ConF_SteerSound: badge(wheel(N), speaker, .56), ConF_TurnSound: badge(flip(uturn(G)), speaker, .56),
  // AutoSteer
  ST_SteerTab: wheel(N), ST_GainTab: gauge(G, A), ConS_Alarm: gauge(N, R),
  ST_NerdAdv: p('M3 6h6M15 6h6M3 12h2M11 12h10M3 18h10M19 18h2', N, 2.2) + ring(12, 6, 2.5, A, 2.2) + ring(8, 12, 2.5, B, 2.2) + ring(16, 18, 2.5, G, 2.2),
  Sensors: badge(wheel(N), p('M1 13h5l3-9 5 17 3-8h6', B, 3.6), .56),
  ConS_Pins: p('M6 4h12a2 2 0 0 1 2 2v12a2 2 0 0 1-2 2H6a2 2 0 0 1-2-2V6a2 2 0 0 1 2-2zM12 20v2M17 20v2M7 20v2M12 2v2M17 2v2M7 2v2M2 12h2M2 17h2M2 7h2M20 12h2M20 17h2M20 7h2') + tint('M9 9h6v6H9z', G, .4) + p('M9 9h6v6H9z', G), // L
  ConS_ModulesSteer: ring(6, 19, 3, A, 2.2) + p('M9 19h8.5a3.5 3.5 0 0 0 0-7h-11a3.5 3.5 0 0 1 0-7H15', N, 2.2) + ring(18, 5, 3, B, 2.2), // L
  ConS_ImplementConfig: p('M4 3h16a2 2 0 0 1 2 2v10a2 2 0 0 1-2 2H4a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2zM8 21h8M12 17v4') + dot(7, 10, 1.8, G) + dot(12, 10, 1.8, A) + dot(17, 10, 1.8, R), // L
  ModePurePursuit: text('P', 7.5, 12, 13, B) + p('M3 20.5c7 0 13-1 17-9.5', B, 2.2) + p('M15.8 11.8 20.3 10.5l1.2 4.6', B, 2.2), ModeStanley: text('S', 7.5, 12, 13, A) + p('M3 20.5c5 0 6-8 17.5-8', A, 2.2) + p('M17.5 9.5l3.3 3-3.3 3', A, 2.2),
  ConST_Danfoss: tint('M3 10l9 5-9 5zM21 10l-9 5 9 5z', B, .3) + p('M3 10l9 5-9 5zM21 10l-9 5 9 5zM12 15V6M8 4.5h8', B),
  ConSt_InvertDirection: ring(12, 7.5, 5.8, N) + text('M', 12, 10.3, 7.5, N) + swap,
  ConSt_InvertRelay: p('M3 9.5h4M17 9.5h4M7 9.5l8-6') + dot(7, 9.5, 1.8, A) + dot(17, 9.5, 1.8, A) + swap,
  ConSt_InvertWAS: p('M4 12.5a8.5 8.5 0 0 1 16 0') + p('M12 12.5l4-6.5', A, 2.4) + dot(12, 12.5, 2, A) + swap,
  ConSt_TurnSensor: badge(wheel(N), p('M2 17h4M18 17h4M6 17 17 7', G, 3.4) + dot(6, 17, 2.6, G) + dot(18, 17, 2.6, G), .54),
  ConSt_TurnSensorCurrent: badge(wheel(N), solid('M13.5 2 4 14h7l-1.5 8L20 10h-7z', A), .54), ConSt_TurnSensorPressure: badge(wheel(N), drop(B), .54),
  ConV_LineWith: p('M4 5h16', N, 1.4) + p('M4 11.5h16', N, 3) + p('M4 19h16', B, 5),
  ConV_MaxAutoSteer: badge(gauge(N, R), wheel(R), .54), con_VehicleFunctionSpeedLimit: badge(gauge(N, R), uturn(B), .54),
  // U-turn
  ConU_UturnDistance: p('M2 2.5h20', R, 2.2) + p('M2 11h20', G, 2, dash) + p('M18 4.5v4.5M16 6l2-1.8L20 6M16 7.7l2 1.8 2-1.8', A, 1.6) + at(4.5, 12.5, .5, omega(B, 4)),
  ConU_UturnLength: omega() + p('M9.5 22v-5M14.5 22v-5', A, 2.8) + p('M20.5 16.5V22M18.8 18l1.7-1.7L22.2 18M18.8 20.7l1.7 1.7 1.7-1.7', A, 1.7),
  ConU_UturnRadius: p('M8 22v-3.5a9 9 0 1 1 8 0V22', B, 2.2) + p('M12 10.5 6.5 6.3M9.3 5.9l-3-.1.6 3', A, 1.9) + dot(12, 10.5, 1.7, A) + text('R', 15.3, 15, 7.5, A),
  ConU_UturnSettling: p('M5 22V9a6 6 0 0 1 12 0', B, 2.2) + p('M17 9c0 4-3.5 4-3.5 7S17 19 17 22', G, 2.2) + p('M17 10v11', X, 1.3, dash) + p('M21.5 9.5V22M19.9 11l1.6-1.7L23.1 11M19.9 20.5l1.6 1.7 1.6-1.7', A, 1.6),
  ConU_UturnSmooth: omega(B, 2.2) + p('M9.5 18.5v-1.5c0-2.5-3.5-3.5-3.5-7.5M14.5 18.5v-1.5c0-2.5 3.5-3.5 3.5-7.5', A, 3),
  // tram lines
  ConT_TramSpacing: p('M3 4h11M3 7.5h11M3 16.5h11M3 20h11', G, 2) + p('M19.5 6v12M17.3 8l2.2-2.2L21.7 8M17.3 16l2.2 2.2 2.2-2.2', A, 1.9),
  ConT_TramOverride: p('M2 5.5h20', N, 2.2) + p('M4 2.5v6M20 2.5v6', G, 2.6) + p('M2 18.5h20', N, 2.2) + p('M9 15.5v6M15 15.5v6', G, 2.6) + p('M9.5 10.5v3M8 12.2l1.5 1.5 1.5-1.5M14.5 13.5v-3M13 11.8l1.5-1.5 1.5 1.5', B, 1.5),
  ConT_TramOverrideDisplay: ring(6.5, 7, 4, G, 2, G) + ring(17.5, 7, 4, R, 2, R) + p('M2 19.5h20', N, 2.4) + p('M6.5 19.5v-4.5M17.5 19.5v-4.5', N, 2.4),
  // vehicle and tool: what each measure is taken between
  ConMa_LiftLowerTime: lift('down'), ConMa_LiftRaiseTime: lift('up'),
  vehiclePageTractor: wide(36, 26, at(9.5, 0, 1.05, tractor(1))), vehiclePageArticulated: wide(36, 26, at(9, 0, 1.05, articulated(0))), vehiclePageHarvester: wide(42, 26, at(7.5, 0, 1, harvester(0))),
  ToolChkFront: wide(60, 26, tractor(13) + mower(35)), ToolChkRear: wide(60, 26, seeder(22) + tractor(31)),
  ToolChkTrailing: wide(60, 26, sprayer(29) + tractor(36.5)), ToolChkTBT: wide(68, 26, cultivator(27) + cart(40) + tractor(46.5)),
  ToolHitch3ptFront: wide(60, 30, tractor(13) + mower(35) + across(35, 18, 44, 23, 28)), ToolHitch3ptRear: wide(60, 30, seeder(22) + tractor(31) + across(15, 20.5, 22, 18, 28)),
  VehicleHitch3ptFront: wide(60, 30, tractor(13) + mower(35) + across(13, 17.5, 35, 18, 28)), VehicleHitch3ptRear: wide(60, 30, seeder(22) + tractor(31) + across(22, 18, 31, 17.5, 28)),
  ToolHitchPageTrailing: wide(60, 30, at(0, 0, 1, sprayer(42)) + dot(42, 18.5, 1.4, A) + across(27.5, 18.5, 42, 18.5, 28)),
  ToolHitchPageTBT: wide(60, 30, cultivator(32) + cart(46) + dot(46, 18.5, 1.4, A) + across(11, 21, 33, 19.5, 28) + across(33, 19.5, 46, 18.5, 28)),
  Hitch: wide(60, 30, p('M17 19.5h7', R, 1.7) + dot(17, 19.5, 1.5, A) + tractor(27) + across(17, 19.5, 27, 17.5, 28)),
  HitchArticulated: wide(60, 30, p('M13 19.5h5', R, 1.7) + dot(13, 19.5, 1.5, A) + articulated(23) + across(13, 19.5, 40, 18.2, 28)),
  AntennaTractorTop: wide(60, 30, at(0, 4, 1, tractor(18) + antenna(25, .5) + across(18, 17.5, 25, .5, -2.5) + upright(.5, 25, 24, 34, 45))),
  AntennaArticulatedTop: wide(60, 30, at(0, 4, 1, articulated(16) + antenna(28, 1.5) + across(28, 1.5, 33, 18.2, -2.5) + upright(1.5, 28, 24, 33, 47))),
  AntennaHarvesterTop: wide(60, 30, at(0, 4, 1, harvester(12) + antenna(30, 3) + across(26, 18, 30, 3, -2.5) + upright(3, 30, 24, 26, 51))),
  AntennaTractorOffset: offset(topTractor, -3), AntennaArticulatedOffset: offset(topArticulated, -11), AntennaHarvesterOffset: offset(topHarvester, -11),
  WheelbaseTractor: axles(topTractor, -11), WheelbaseArticulated: axles(topArticulated, -12), WheelbaseHarvester: axles(topHarvester, -10),
  TrackWidthTractor: track(topTractor, 6), TrackWidthArticulated: track(topArticulated, 6), TrackWidthHarvester: track(topHarvester, 6.5, -10),
  ToolHitchPivotOffsetNeg: pivot(17, 6), ToolHitchPivotOffsetPos: pivot(6, 17),
  ToolOffsetPositiveRight: wide(36, 24, at(16, 14.5, .85, topTractor) + p('M16 1v17', B, 1, 'stroke-dasharray="1.5 1.5"') + boomTop(12, 30, 18.3, R) + across(16, 18.3, 21, 18.3, 22)),
  ToolOverlap: wide(36, 24, area(2, 1, 13, 22) + at(20, 14, .8, topTractor) + boomTop(9, 31, 18.5, R) + area(9, 19.7, 22, 3.3) + area(9, 1, 6, 22, .45) + heads(9, 15, 5)),
  SwitchActiveClosed: switches(true), SwitchActiveOpen: switches(false),
  SectionOnLookAhead: ahead(area(1, 7, 21, 15), 22, 12, G, 12, 22), SectionLookAheadOff: ahead(area(22, 7, 13, 15), 22, 12, R, 12, 22), SectionLookAheadDelay: ahead(area(9, 7, 26, 15), 9, 17, G, 9, 17),
};

const out = path.join(path.dirname(fileURLToPath(import.meta.url)), '..', 'Shared', 'AgOpenWeb.RemoteServer', 'wwwroot', 'icons');
const names = process.argv.slice(2).length ? process.argv.slice(2) : Object.keys(ICONS);
const svg = n => {
  const { w, h, s } = ICONS[n].s ? ICONS[n] : { w: 24, h: 24, s: ICONS[n] }, k = 256 / 24;
  return [Math.round(w * k), Math.round(h * k), `<svg xmlns="http://www.w3.org/2000/svg" width="${Math.round(w * k)}" height="${Math.round(h * k)}" viewBox="0 0 ${w} ${h}" fill="none" stroke-linecap="round" stroke-linejoin="round">${s}</svg>`];
};
for (const n of names) if (!ICONS[n]) throw new Error('no drawing for ' + n);

const prof = fs.mkdtempSync(path.join(os.tmpdir(), 'icones-')), port = 9391;
const chrome = spawn('google-chrome', ['--headless=new', `--remote-debugging-port=${port}`, `--user-data-dir=${prof}`, '--no-first-run', 'about:blank'], { stdio: 'ignore' });
try {
  let tab;
  for (let i = 0; i < 60 && !tab; i++) {
    await new Promise(r => setTimeout(r, 250));
    try { tab = (await (await fetch(`http://127.0.0.1:${port}/json`)).json()).find(t => t.type === 'page'); } catch { /* starting */ }
  }
  const ws = new WebSocket(tab.webSocketDebuggerUrl);
  await new Promise(r => { ws.onopen = r; });
  const answer = new Promise(r => { ws.onmessage = m => r(JSON.parse(m.data)); });
  const draw = `Promise.all(${JSON.stringify(names.map(svg))}.map(async ([w, h, s]) => { const i = new Image(); i.src = 'data:image/svg+xml,' + encodeURIComponent(s); await i.decode(); const c = document.createElement('canvas'); c.width = w; c.height = h; c.getContext('2d').drawImage(i, 0, 0, w, h); return c.toDataURL('image/png').split(',')[1]; }))`;
  ws.send(JSON.stringify({ id: 1, method: 'Runtime.evaluate', params: { expression: draw, awaitPromise: true, returnByValue: true } }));
  const r = await answer, pngs = r.result?.result?.value;
  if (!Array.isArray(pngs)) throw new Error(JSON.stringify(r).slice(0, 400));
  names.forEach((n, i) => fs.writeFileSync(path.join(out, n + '.png'), Buffer.from(pngs[i], 'base64')));
  console.log(names.length + ' icons drawn');
} finally {
  chrome.kill();
  await new Promise(r => setTimeout(r, 500));
  fs.rmSync(prof, { recursive: true, force: true, maxRetries: 5 });
}
