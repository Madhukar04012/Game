// Apex Coast: procedural textures (no image downloads needed).
import * as THREE from 'three';

// Seeded random and tileable value noise.
export function rng(seed) { let s = seed >>> 0 || 1; return () => { s ^= s << 13; s >>>= 0; s ^= s >> 17; s ^= s << 5; s >>>= 0; return s / 4294967296; }; }

function lattice(period, seed) {
  const r = rng(seed), g = new Float32Array(period * period);
  for (let i = 0; i < g.length; i++) g[i] = r();
  return (x, y) => g[(((y % period) + period) % period) * period + (((x % period) + period) % period)];
}
// fbm(u,v) with u,v in [0,1) that tiles seamlessly.
export function makeFbm(octaves, base, seed) {
  const L = []; for (let o = 0; o < octaves; o++) L.push({ f: lattice(base << o, seed + o * 101), p: base << o, a: Math.pow(0.5, o) });
  const norm = L.reduce((s, l) => s + l.a, 0);
  return (u, v) => {
    let s = 0;
    for (const l of L) {
      const x = u * l.p, y = v * l.p, xi = Math.floor(x), yi = Math.floor(y), fx = x - xi, fy = y - yi;
      const sx = fx * fx * (3 - 2 * fx), sy = fy * fy * (3 - 2 * fy);
      const a = l.f(xi, yi), b = l.f(xi + 1, yi), c = l.f(xi, yi + 1), d = l.f(xi + 1, yi + 1);
      s += l.a * (a + (b - a) * sx + (c - a) * sy + (a - b - c + d) * sx * sy);
    }
    return s / norm;
  };
}
// Worley-ish cells for pebbles and cracks (tileable).
function makeCells(n, seed) {
  const r = rng(seed), G = Math.max(2, Math.round(Math.sqrt(n))), px = new Float32Array(G * G), py = new Float32Array(G * G);
  for (let i = 0; i < G * G; i++) { px[i] = r(); py[i] = r(); }
  return (u, v) => {
    const x = u * G, y = v * G, xi = Math.floor(x), yi = Math.floor(y);
    let d1 = 9, d2 = 9;
    for (let a = -1; a <= 1; a++) for (let b = -1; b <= 1; b++) {
      const cx = xi + a, cy = yi + b, k = (((cy % G) + G) % G) * G + (((cx % G) + G) % G);
      const dx = cx + px[k] - x, dy = cy + py[k] - y, d = dx * dx + dy * dy;
      if (d < d1) { d2 = d1; d1 = d; } else if (d < d2) d2 = d;
    }
    return [Math.sqrt(d1) / G, Math.sqrt(d2) / G];
  };
}
function dataTex(w, h, data, opts = {}) {
  const t = new THREE.DataTexture(data, w, h, THREE.RGBAFormat, THREE.UnsignedByteType);
  t.wrapS = t.wrapT = THREE.RepeatWrapping;
  t.magFilter = THREE.LinearFilter; t.minFilter = THREE.LinearMipmapLinearFilter; t.generateMipmaps = true;
  t.anisotropy = opts.aniso || 4;
  if (opts.srgb) t.colorSpace = THREE.SRGBColorSpace;
  t.needsUpdate = true;
  return t;
}
// Build colour, normal and roughness maps from a height and colour function.
function material(w, h, fn, opts) {
  const col = new Uint8Array(w * h * 4), hgt = new Float32Array(w * h), rough = new Uint8Array(w * h * 4);
  for (let y = 0; y < h; y++) for (let x = 0; x < w; x++) {
    const o = fn(x / w, y / h, x, y), i = y * w + x;
    col[i * 4] = o.r; col[i * 4 + 1] = o.g; col[i * 4 + 2] = o.b; col[i * 4 + 3] = o.a == null ? 255 : o.a;
    hgt[i] = o.h; const rr = Math.max(0, Math.min(255, o.rough * 255));
    rough[i * 4] = 255; rough[i * 4 + 1] = rr; rough[i * 4 + 2] = 0; rough[i * 4 + 3] = 255;
  }
  const nrm = new Uint8Array(w * h * 4), k = opts.bump || 2;
  for (let y = 0; y < h; y++) for (let x = 0; x < w; x++) {
    const l = hgt[y * w + ((x - 1 + w) % w)], r = hgt[y * w + ((x + 1) % w)], u = hgt[((y - 1 + h) % h) * w + x], d = hgt[((y + 1) % h) * w + x];
    let nx = (l - r) * k, ny = (u - d) * k, nz = 1; const len = Math.hypot(nx, ny, nz); nx /= len; ny /= len; nz /= len;
    const i = (y * w + x) * 4; nrm[i] = (nx * 0.5 + 0.5) * 255; nrm[i + 1] = (ny * 0.5 + 0.5) * 255; nrm[i + 2] = (nz * 0.5 + 0.5) * 255; nrm[i + 3] = 255;
  }
  return { map: dataTex(w, h, col, { srgb: true, aniso: opts.aniso }), normalMap: dataTex(w, h, nrm, { aniso: opts.aniso }), roughnessMap: dataTex(w, h, rough, { aniso: opts.aniso }) };
}
const C = (r, g, b) => ({ r, g, b });
const mix = (a, b, t) => a + (b - a) * t;
const clamp01 = v => v < 0 ? 0 : v > 1 ? 1 : v;

// Asphalt road strip: u runs across the 14 m road, v along 28 m of it.
export function roadTextures(res, aniso) {
  const W = res, H = res * 4, f = makeFbm(5, 16, 3), g = makeFbm(3, 64, 9), cells = makeCells(1400, 7), wear = makeFbm(3, 4, 21);
  const R = rng(5), speck = new Float32Array(W * H); for (let i = 0; i < W * H; i++) speck[i] = R();
  return material(W, H, (u, v, x, y) => {
    const n = f(u, v), fine = g(u * 0.25, v), sp = speck[y * W + x];
    const [d1] = cells(u, v * 4 % 1);
    let base = 52 + n * 26 + (sp - 0.5) * 34 + fine * 10;
    let h = n * 0.4 + sp * 0.35 + (d1 < 0.004 ? 0.4 : 0);
    // darker tyre lines where cars run
    const lane = Math.exp(-Math.pow((u - 0.32) / 0.06, 2)) + Math.exp(-Math.pow((u - 0.68) / 0.06, 2));
    base -= lane * 9 * (0.6 + wear(u, v) * 0.8);
    let rough = 0.86 - lane * 0.1 + (sp - 0.5) * 0.08;
    let r = base, gg = base + 1, b = base + 4;
    // painted lines: solid edge lines and dashed centre lines
    const edge = (u > 0.035 && u < 0.058) || (u > 0.942 && u < 0.965);
    const dash = ((Math.abs(u - 1 / 3) < 0.011) || (Math.abs(u - 2 / 3) < 0.011)) && (v % 0.5) < 0.22;
    if (edge || dash) { const paint = 205 + n * 30 - wear(u * 3 % 1, v) * 40; r = paint; gg = paint; b = paint - 6; h += 0.25; rough = 0.62; }
    return { r, g: gg, b, h, rough };
  }, { bump: 3, aniso });
}

export function grassTexture(res, aniso) {
  const f = makeFbm(5, 8, 11), g = makeFbm(4, 64, 12), R = rng(13), blade = new Float32Array(res * res); for (let i = 0; i < blade.length; i++) blade[i] = R();
  return material(res, res, (u, v, x, y) => {
    const n = f(u, v), m = g(u, v), b = blade[y * res + x];
    const dry = clamp01((n - 0.55) * 3);
    const r = mix(52, 132, dry) + (b - 0.5) * 30 + m * 20, gg = mix(92, 124, dry) + (b - 0.5) * 40 + m * 30, bb = mix(34, 60, dry) + (b - 0.5) * 16;
    return { r, g: gg, b: bb, h: b * 0.5 + m * 0.5, rough: 0.95 };
  }, { bump: 1.5, aniso });
}
export function sandTexture(res, aniso) {
  const f = makeFbm(4, 6, 31), g = makeFbm(3, 48, 32), R = rng(33), sp = new Float32Array(res * res); for (let i = 0; i < sp.length; i++) sp[i] = R();
  return material(res, res, (u, v, x, y) => {
    const n = f(u, v), ripple = Math.sin((u * 30 + n * 6) * Math.PI * 2) * 0.5 + 0.5, s = sp[y * res + x];
    const k = 206 + n * 22 + (s - 0.5) * 26 + ripple * 6;
    return { r: k, g: k * 0.9, b: k * 0.7, h: ripple * 0.4 + s * 0.3 + g(u, v) * 0.3, rough: 0.92 };
  }, { bump: 1.2, aniso });
}
export function rockTexture(res, aniso) {
  const f = makeFbm(6, 4, 41), cells = makeCells(90, 42), g = makeFbm(4, 32, 43);
  return material(res, res, (u, v) => {
    const n = f(u, v), [d1, d2] = cells(u, v), crack = clamp01((d2 - d1) * 30), fine = g(u, v);
    const k = 92 + n * 70 + fine * 30 - (1 - crack) * 40;
    return { r: k * 1.02, g: k * 0.96, b: k * 0.9, h: n * 0.7 + fine * 0.3 + crack * 0.4, rough: 0.82 - fine * 0.1 };
  }, { bump: 4, aniso });
}
export function dirtTexture(res, aniso) {
  const f = makeFbm(5, 8, 51), cells = makeCells(500, 52), g = makeFbm(3, 64, 53);
  return material(res, res, (u, v) => {
    const n = f(u, v), [d1] = cells(u, v), peb = d1 < 0.012 ? 1 : 0, fine = g(u, v);
    const k = 110 + n * 40 + fine * 20 + peb * 30;
    return { r: k * 1.05, g: k * 0.9, b: k * 0.68, h: n * 0.5 + peb * 0.5 + fine * 0.2, rough: 0.93 };
  }, { bump: 2.5, aniso });
}
// Large-scale variation used to break up tiling on the ground.
export function macroTexture() {
  const f = makeFbm(5, 4, 61), w = 256, d = new Uint8Array(w * w * 4);
  for (let y = 0; y < w; y++) for (let x = 0; x < w; x++) { const v = f(x / w, y / w) * 255, i = (y * w + x) * 4; d[i] = d[i + 1] = d[i + 2] = v; d[i + 3] = 255; }
  return dataTex(w, w, d, {});
}
// Ocean normal map for the water shader.
export function waterNormals(res) {
  const f = makeFbm(6, 8, 71), w = res, h = new Float32Array(w * w);
  for (let y = 0; y < w; y++) for (let x = 0; x < w; x++) {
    const u = x / w, v = y / w;
    h[y * w + x] = f(u, v) + 0.25 * Math.sin((u * 6 + v * 4) * Math.PI * 2) * 0.2;
  }
  const d = new Uint8Array(w * w * 4), k = 6;
  for (let y = 0; y < w; y++) for (let x = 0; x < w; x++) {
    const l = h[y * w + (x - 1 + w) % w], r = h[y * w + (x + 1) % w], u2 = h[((y - 1 + w) % w) * w + x], dd = h[((y + 1) % w) * w + x];
    let nx = (l - r) * k, ny = (u2 - dd) * k, nz = 1; const len = Math.hypot(nx, ny, nz);
    const i = (y * w + x) * 4; d[i] = (nx / len * 0.5 + 0.5) * 255; d[i + 1] = (ny / len * 0.5 + 0.5) * 255; d[i + 2] = (nz / len * 0.5 + 0.5) * 255; d[i + 3] = 255;
  }
  return dataTex(w, w, d, {});
}
// Facades: wall colour with window grid; windows are glossy so they reflect the sky.
export function facadeTextures() {
  const w = 256, R = rng(81), col = new Uint8Array(w * w * 4), rough = new Uint8Array(w * w * 4), metal = new Uint8Array(w * w * 4);
  const lit = []; for (let i = 0; i < 64; i++) lit.push(R());
  for (let y = 0; y < w; y++) for (let x = 0; x < w; x++) {
    const cx = x % 32, cy = y % 32, win = cx > 4 && cx < 28 && cy > 8 && cy < 26, mull = win && (cx === 16);
    const i = (y * w + x) * 4, t = lit[((y >> 5) * 8 + (x >> 5)) % 64];
    if (win && !mull) { const k = 40 + t * 50; col[i] = k * 0.55; col[i + 1] = k * 0.7; col[i + 2] = k; rough[i + 1] = 18; metal[i + 2] = 140; }
    else { const k = 228 - (cy < 3 ? 30 : 0) + (R() - 0.5) * 10; col[i] = col[i + 1] = col[i + 2] = k; rough[i + 1] = 220; metal[i + 2] = 0; }
    col[i + 3] = rough[i + 3] = metal[i + 3] = 255; rough[i] = 255;
  }
  for (let i = 0; i < w * w; i++) rough[i * 4 + 2] = metal[i * 4 + 2];
  return { map: dataTex(w, w, col, { srgb: true }), roughMetal: dataTex(w, w, rough, {}) };
}

// Alpha cut-out textures drawn on a canvas (leaves, palm fronds, grass blades, smoke).
function canvasTex(w, h, draw) {
  const c = document.createElement('canvas'); c.width = w; c.height = h;
  const g = c.getContext('2d'); if (g) draw(g, w, h);
  const t = new THREE.CanvasTexture(c); t.colorSpace = THREE.SRGBColorSpace; t.anisotropy = 4;
  return t;
}
export function leafTexture(flowers, seed) {
  const R = rng(seed);
  return canvasTex(256, 256, (g, w, h) => {
    g.clearRect(0, 0, w, h);
    for (let i = 0; i < 420; i++) {
      const a = R() * Math.PI * 2, rad = Math.sqrt(R()) * 108, x = 128 + Math.cos(a) * rad, y = 128 + Math.sin(a) * rad;
      const l = 10 + R() * 9, sh = R();
      g.save(); g.translate(x, y); g.rotate(R() * 6.28);
      g.fillStyle = `rgb(${(38 + sh * 40) | 0},${(80 + sh * 60) | 0},${(28 + sh * 24) | 0})`;
      g.beginPath(); g.ellipse(0, 0, l, l * 0.42, 0, 0, 7); g.fill(); g.restore();
      if (flowers && R() < 0.28) { g.fillStyle = R() < 0.5 ? '#d8262c' : '#f0463a'; g.beginPath(); g.arc(x + 4, y - 3, 3 + R() * 4, 0, 7); g.fill(); }
    }
  });
}
export function frondTexture() {
  return canvasTex(64, 256, (g, w, h) => {
    g.clearRect(0, 0, w, h); g.strokeStyle = '#5b6b2a'; g.lineWidth = 3; g.beginPath(); g.moveTo(32, 0); g.lineTo(32, h); g.stroke();
    for (let y = 6; y < h; y += 5) {
      const len = 28 * Math.sin(Math.PI * y / h) + 4, sh = (y * 37) % 40;
      g.strokeStyle = `rgb(${50 + sh},${100 + sh},${36})`; g.lineWidth = 3;
      g.beginPath(); g.moveTo(32, y); g.lineTo(32 - len, y + 10); g.moveTo(32, y); g.lineTo(32 + len, y + 10); g.stroke();
    }
  });
}
export function needleTexture() {
  const R = rng(91);
  return canvasTex(256, 128, (g, w, h) => {
    g.clearRect(0, 0, w, h);
    for (let i = 0; i < 900; i++) {
      const x = R() * w, y = R() * h * (1 - Math.abs(x / w - 0.5) * 1.2), sh = R();
      if (y < 4) continue;
      g.strokeStyle = `rgb(${(26 + sh * 25) | 0},${(56 + sh * 40) | 0},${(30 + sh * 20) | 0})`; g.lineWidth = 2;
      g.beginPath(); g.moveTo(x, h - y); g.lineTo(x + (R() - 0.5) * 10, h - y + 9); g.stroke();
    }
  });
}
export function grassBladeTexture() {
  const R = rng(101);
  return canvasTex(128, 128, (g, w, h) => {
    g.clearRect(0, 0, w, h);
    for (let i = 0; i < 70; i++) {
      const x = 6 + R() * (w - 12), top = h * (0.05 + R() * 0.5), bend = (R() - 0.5) * 26, sh = R();
      g.strokeStyle = `rgb(${(60 + sh * 70) | 0},${(105 + sh * 50) | 0},${(35 + sh * 20) | 0})`; g.lineWidth = 2 + R() * 2;
      g.beginPath(); g.moveTo(x, h); g.quadraticCurveTo(x + bend * 0.3, (h + top) / 2, x + bend, top); g.stroke();
      if (R() < 0.05) { g.fillStyle = R() < 0.5 ? '#f3e27a' : '#ffffff'; g.beginPath(); g.arc(x + bend, top, 3, 0, 7); g.fill(); }
    }
  });
}
export function smokeTexture() {
  const f = makeFbm(4, 4, 111), w = 128, d = new Uint8Array(w * w * 4);
  for (let y = 0; y < w; y++) for (let x = 0; x < w; x++) {
    const dx = x / w - 0.5, dy = y / w - 0.5, r = Math.hypot(dx, dy) * 2, n = f(x / w, y / w);
    const a = clamp01(1 - r) ** 1.6 * (0.55 + n * 0.6);
    const i = (y * w + x) * 4; d[i] = d[i + 1] = d[i + 2] = 255; d[i + 3] = clamp01(a) * 255;
  }
  const t = dataTex(w, w, d, {}); t.wrapS = t.wrapT = THREE.ClampToEdgeWrapping; return t;
}
export function bannerTexture() {
  return canvasTex(1024, 128, (g, w, h) => {
    g.fillStyle = '#0b4f5e'; g.fillRect(0, 0, w, h); g.fillStyle = '#e0303a'; g.fillRect(0, h - 18, w, 18);
    g.fillStyle = '#fff'; g.font = '900 72px Archivo, Arial Black, sans-serif'; g.textAlign = 'center'; g.textBaseline = 'middle';
    g.fillText('APEX COAST  ·  START / FINISH', w / 2, h / 2 - 8);
  });
}
export function checkerTexture() {
  const w = 64, h = 16, d = new Uint8Array(w * h * 4);
  for (let y = 0; y < h; y++) for (let x = 0; x < w; x++) { const k = ((x >> 3) + (y >> 3)) % 2 ? 22 : 240, i = (y * w + x) * 4; d[i] = d[i + 1] = d[i + 2] = k; d[i + 3] = 255; }
  const t = dataTex(w, h, d, { srgb: true }); t.magFilter = THREE.NearestFilter; return t;
}
export function kerbTexture() {
  const w = 16, h = 64, d = new Uint8Array(w * h * 4);
  for (let y = 0; y < h; y++) for (let x = 0; x < w; x++) { const i = (y * w + x) * 4, red = y < 32; d[i] = red ? 205 : 238; d[i + 1] = red ? 30 : 238; d[i + 2] = red ? 36 : 232; d[i + 3] = 255; }
  return dataTex(w, h, d, { srgb: true });
}
