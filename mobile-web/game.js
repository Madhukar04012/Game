// Apex Coast: renderer, quality presets, input (keyboard, gamepad, touch), camera, sound, HUD and game flow.
import * as THREE from 'three';
import { buildWorld } from './world.js';
import { loadCarModels, makeCar } from './cars.js';
import { makeSmoke, makeSkids, makeComposer } from './fx.js';

const S = window.ApexSim, T = S.track, RH = S.ROAD_HALF;
const $ = id => document.getElementById(id);
const { clamp, lerp, smooth } = S;
const isTouch = matchMedia('(pointer:coarse)').matches && !matchMedia('(pointer:fine)').matches;

// ---------- saved settings and records ----------
const STORE = 'apexcoast.web.v1';
const save = { car: 'vexa', laps: 3, diff: 'normal', autoGas: false, sound: true, best: {}, gfx: 'auto', bright: 'normal' };
try { Object.assign(save, JSON.parse(localStorage.getItem(STORE) || '{}')); } catch (e) {}
const persist = () => { try { localStorage.setItem(STORE, JSON.stringify(save)); } catch (e) {} };

// ---------- quality presets ----------
const PRESETS = {
  low:    { label: 'Low',    minPR: 0.6, maxPR: 1,    shadow: 0,    shadowRange: 0,   aniso: 2,  texRes: 256,  terrainStep: 20, farStep: 100, fogDensity: 0.00055, waterReflect: 0,    waterTex: 128, trees: 0.45, grass: 0,      grassFar: 0,   rocks: 120,  buildings: 90,  houses: 70,  crowd: false, treeShadows: false, cloudOct: 3, msaa: 0, smaa: false, bloom: false, ao: 0,  blurSamples: 0,  post: false, smoke: 160, skids: 1200, lodOnly: true },
  medium: { label: 'Medium', minPR: 0.7, maxPR: 1.25, shadow: 2048, shadowRange: 70,  aniso: 4,  texRes: 512,  terrainStep: 10, farStep: 50,  fogDensity: 0.0005,  waterReflect: 0,    waterTex: 256, trees: 1,    grass: 15000,  grassFar: 60,  rocks: 300,  buildings: 130, houses: 110, crowd: true,  treeShadows: false, cloudOct: 4, msaa: 0, smaa: true,  bloom: true,  ao: 0,  blurSamples: 8,  post: true,  smoke: 300, skids: 2500, lodDist: 22 },
  high:   { label: 'High',   minPR: 0.8, maxPR: 1.5,  shadow: 4096, shadowRange: 90,  aniso: 8,  texRes: 1024, terrainStep: 5,  farStep: 50,  fogDensity: 0.00045, waterReflect: 512,  waterTex: 512, trees: 2,    grass: 60000,  grassFar: 90,  rocks: 650,  buildings: 150, houses: 140, crowd: true,  treeShadows: true,  cloudOct: 5, msaa: 4, smaa: false, bloom: true,  ao: 0,  blurSamples: 12, post: true,  smoke: 500, skids: 4000, lodDist: 40 },
  ultra:  { label: 'Ultra',  minPR: 1,   maxPR: 2,    shadow: 8192, shadowRange: 110, aniso: 16, texRes: 1024, terrainStep: 4,  farStep: 25,  fogDensity: 0.0004,  waterReflect: 1024, waterTex: 512, trees: 4,    grass: 220000, grassFar: 140, rocks: 1300, buildings: 150, houses: 190, crowd: true,  treeShadows: true,  cloudOct: 6, msaa: 8, smaa: false, bloom: true,  ao: 16, blurSamples: 16, post: true,  smoke: 800, skids: 6000, fullOnly: true }
};
const ORDER = ['low', 'medium', 'high', 'ultra'];
const BRIGHT = { dim: 0.8, normal: 1.0, bright: 1.25 };

// ---------- renderer ----------
const canvas = $('gl');
const dpr = window.devicePixelRatio || 1;
const renderer = new THREE.WebGLRenderer({ canvas, antialias: false, powerPreference: 'high-performance', stencil: false });
renderer.outputColorSpace = THREE.SRGBColorSpace;
renderer.toneMapping = THREE.ACESFilmicToneMapping;
renderer.toneMappingExposure = BRIGHT[save.bright] || 1;
renderer.shadowMap.enabled = true;
renderer.shadowMap.type = THREE.PCFSoftShadowMap;
const gl = renderer.getContext();
let gpuName = '';
try { const ext = gl.getExtension('WEBGL_debug_renderer_info'); gpuName = String(ext ? gl.getParameter(ext.UNMASKED_RENDERER_WEBGL) : gl.getParameter(gl.RENDERER) || ''); } catch (e) {}
const maxTex = renderer.capabilities.maxTextureSize || 4096;
const maxSamples = renderer.capabilities.maxSamples || 4;

function detectPreset() {
  const g = gpuName.toLowerCase();
  if (isTouch) return /apple|adreno 7|mali-g7|mali-g9|xclipse/.test(g) ? 'medium' : 'low';
  if (/swiftshader|llvmpipe|software|microsoft basic/.test(g)) return 'low';
  if (/rtx\s*(50[6-9]0|40[7-9]0|3090|3080)|rx\s*(79|90)\d0/.test(g)) return 'ultra';
  if (/rtx|rx\s*[67]\d\d0|arc\s*a7|apple m\d (pro|max|ultra)|radeon pro/.test(g)) return 'high';
  if (/gtx|radeon|rx|iris xe|apple m|780m|680m|arc/.test(g)) return 'medium';
  if (/intel|uhd|hd graphics|mali|adreno/.test(g)) return 'low';
  return 'medium';
}
let autoPreset = detectPreset();
const presetKey = () => save.gfx === 'auto' ? autoPreset : save.gfx;
function qualityFor(key) {
  const q = Object.assign({}, PRESETS[key]);
  q.shadow = Math.min(q.shadow, maxTex >= 16384 ? 8192 : 4096);
  q.msaa = Math.min(q.msaa, maxSamples);
  q.aniso = Math.min(q.aniso, renderer.capabilities.getMaxAnisotropy());
  return q;
}
let q = qualityFor(presetKey());

const scene = new THREE.Scene();
const camera = new THREE.PerspectiveCamera(60, 1, 0.3, 12000);
const sunDir = new THREE.Vector3(380, 420, 140).normalize();

// ---------- terrain height lookup (spatial grid over the track) ----------
const CELL = 40, grid = new Map();
for (let i = 0; i < T.N; i++) { const k = Math.floor(T.x[i] / CELL) + ',' + Math.floor(T.z[i] / CELL); (grid.get(k) || grid.set(k, []).get(k)).push(i); }
function nearestTrack(x, z) {
  const cx = Math.floor(x / CELL), cz = Math.floor(z / CELL);
  let best = -1, bd = Infinity;
  for (let a = -2; a <= 2; a++) for (let b = -2; b <= 2; b++) {
    const l = grid.get((cx + a) + ',' + (cz + b)); if (!l) continue;
    for (const i of l) { const d = (T.x[i] - x) ** 2 + (T.z[i] - z) ** 2; if (d < bd) { bd = d; best = i; } }
  }
  return best < 0 ? null : { i: best, d: Math.sqrt(bd) };
}
function height(x, z) {
  const raw = S.rawHeight(x, z), n = nearestTrack(x, z);
  if (!n) return raw;
  const w = smooth(RH + 4, RH + 42, n.d);
  return lerp(T.y[n.i] - 0.12, Math.max(raw, T.y[n.i] - 14), w);
}

// ---------- graphics state that a preset change rebuilds ----------
const gfx = { world: null, post: null, smoke: null, skids: null, models: null, pr: 1 };
function pixelRatioFor() { return clamp(Math.min(dpr, q.maxPR) * (q.maxPR > 1.5 && dpr < 1.5 ? 1.25 : 1), q.minPR, q.maxPR); }
function resize() {
  const w = window.innerWidth, h = window.innerHeight;
  renderer.setPixelRatio(gfx.pr);
  renderer.setSize(w, h, false);
  camera.aspect = w / h; camera.updateProjectionMatrix();
  if (gfx.post) gfx.post.setSize(w, h);
  sizeMap();
}
function buildGraphics() {
  if (gfx.world) gfx.world.dispose();
  if (gfx.post) gfx.post.dispose();
  if (gfx.smoke) gfx.smoke.dispose();
  if (gfx.skids) gfx.skids.dispose();
  gfx.pr = pixelRatioFor(); renderer.setPixelRatio(gfx.pr);
  renderer.shadowMap.enabled = !!q.shadow;
  gfx.world = buildWorld({ S, q, height, nearestTrack, sunDir, renderer, scene });
  gfx.smoke = makeSmoke(scene, q.smoke);
  gfx.skids = makeSkids(scene, q.skids);
  gfx.post = q.post ? makeComposer(renderer, scene, camera, q, window.innerWidth, window.innerHeight, [gfx.world.grassGroup, ...gfx.world.treeMeshes]) : null;
  scene.traverse(o => { if (o.material && o.material.needsUpdate !== undefined) o.material.needsUpdate = true; });
  resize();
}

// ---------- sound (Web Audio, synthesised) ----------
const audio = { ctx: null, on: save.sound };
function initAudio() {
  if (audio.ctx) { if (audio.ctx.state === 'suspended') audio.ctx.resume().catch(() => {}); return; }
  const AC = window.AudioContext || window.webkitAudioContext; if (!AC) return;
  let ctx; try { ctx = new AC(); } catch (e) { return; }
  audio.ctx = ctx;
  const master = ctx.createGain(); master.gain.value = audio.on ? 0.55 : 0; master.connect(ctx.destination); audio.master = master;
  const o1 = ctx.createOscillator(), o2 = ctx.createOscillator(), o3 = ctx.createOscillator();
  o1.type = 'sawtooth'; o2.type = 'square'; o3.type = 'sawtooth';
  const ef = ctx.createBiquadFilter(); ef.type = 'lowpass'; ef.frequency.value = 900; ef.Q.value = 3;
  const eg = ctx.createGain(); eg.gain.value = 0;
  const g2 = ctx.createGain(); g2.gain.value = 0.35;
  o1.connect(ef); o2.connect(g2); g2.connect(ef); o3.connect(ef); ef.connect(eg); eg.connect(master);
  o1.start(); o2.start(); o3.start();
  Object.assign(audio, { o1, o2, o3, ef, eg });
  const nb = ctx.createBuffer(1, ctx.sampleRate * 2, ctx.sampleRate), d = nb.getChannelData(0);
  for (let i = 0; i < d.length; i++) d[i] = Math.random() * 2 - 1;
  audio.noiseBuf = nb;
  const mkNoise = (type, f, qv) => { const s = ctx.createBufferSource(); s.buffer = nb; s.loop = true; const fl = ctx.createBiquadFilter(); fl.type = type; fl.frequency.value = f; fl.Q.value = qv; const g = ctx.createGain(); g.gain.value = 0; s.connect(fl); fl.connect(g); g.connect(master); s.start(); return { g, fl }; };
  audio.skid = mkNoise('bandpass', 1500, 3);
  audio.wind = mkNoise('lowpass', 500, 0.7);
  audio.waves = mkNoise('lowpass', 380, 0.5);
  audio.nos = mkNoise('bandpass', 2600, 1.2);
}
function setSound(on) { audio.on = on; save.sound = on; persist(); if (audio.master) audio.master.gain.value = on ? 0.55 : 0; $('soundBtn').textContent = 'Sound: ' + (on ? 'on' : 'off'); renderOpts(); }
function beep(freq, len, vol) {
  if (!audio.ctx || !audio.on) return;
  const ctx = audio.ctx, o = ctx.createOscillator(), g = ctx.createGain(), t = ctx.currentTime;
  o.type = 'square'; o.frequency.value = freq; g.gain.setValueAtTime(vol || 0.25, t); g.gain.exponentialRampToValueAtTime(0.001, t + len);
  o.connect(g); g.connect(audio.master); o.start(t); o.stop(t + len + 0.02);
}
function thump(vol) {
  if (!audio.ctx || !audio.on) return;
  const ctx = audio.ctx, s = ctx.createBufferSource(), f = ctx.createBiquadFilter(), g = ctx.createGain(), t = ctx.currentTime;
  s.buffer = audio.noiseBuf; f.type = 'lowpass'; f.frequency.value = 260; g.gain.setValueAtTime(clamp(vol, 0.05, 0.9), t); g.gain.exponentialRampToValueAtTime(0.001, t + 0.35);
  s.connect(f); f.connect(g); g.connect(audio.master); s.start(t); s.stop(t + 0.4);
}
function updateAudio(car, dt, inRace) {
  if (!audio.ctx) return;
  const t = audio.ctx.currentTime, k = 0.06;
  const sp = Math.abs(car.vF), top = car.spec.top;
  gearOf(car); const rpm = car.rpm || 0;
  const base = 52 + rpm * 150 + (car.nitroOn ? 12 : 0);
  audio.o1.frequency.setTargetAtTime(base, t, k);
  audio.o2.frequency.setTargetAtTime(base * 0.5, t, k);
  audio.o3.frequency.setTargetAtTime(base * 1.007, t, k);
  audio.ef.frequency.setTargetAtTime(500 + rpm * 1700 + car.input.throttle * 500, t, k);
  audio.eg.gain.setTargetAtTime(inRace ? 0.07 + car.input.throttle * 0.07 + rpm * 0.04 : 0.0, t, 0.15);
  const skid = inRace && !car.offroad ? clamp(car.slip * 1.2 + (car.braking && sp > 12 ? 0.35 : 0), 0, 1) : 0;
  audio.skid.g.gain.setTargetAtTime(skid * 0.22, t, 0.05);
  audio.wind.g.gain.setTargetAtTime(inRace ? clamp(sp / top, 0, 1) * 0.18 + (car.offroad ? 0.1 : 0) : 0, t, 0.2);
  audio.wind.fl.frequency.setTargetAtTime(car.offroad ? 260 : 500, t, 0.2);
  audio.nos.g.gain.setTargetAtTime(car.nitroOn ? 0.09 : 0, t, 0.08);
  audio.waves.g.gain.setTargetAtTime(inRace ? 0.015 : 0.06 + 0.04 * Math.sin(performance.now() / 1700), t, 0.4);
}

// ---------- gears ----------
const GEARS = [0, 0.16, 0.3, 0.45, 0.61, 0.79, 1.2];
function gearOf(car) {
  const f = car.vF / car.spec.top;
  if (car.vF < -0.5) { car.rpm = clamp(-car.vF / 12, 0.1, 1); return 'R'; }
  if (Math.abs(car.vF) < 0.5 && car.input.throttle === 0) { car.rpm = 0.08; return 'N'; }
  let gI = 1; while (gI < 6 && f > GEARS[gI]) gI++;
  const lo = GEARS[gI - 1], hi = GEARS[gI];
  car.rpm = clamp(0.28 + 0.72 * (f - lo) / (hi - lo), 0.2, 1);
  return String(gI);
}

// ---------- input: keyboard, gamepad, touch ----------
const held = new Set(), keys = new Set(), pointers = new Map();
function padKeyAt(x, y) { const el = document.elementFromPoint(x, y); const b = el && el.closest && el.closest('[data-k]'); return b ? b.dataset.k : null; }
function refreshPad() { held.clear(); for (const k of pointers.values()) if (k) held.add(k); document.querySelectorAll('.k').forEach(b => b.classList.toggle('on', held.has(b.dataset.k))); }
$('pad').addEventListener('pointerdown', e => { const k = padKeyAt(e.clientX, e.clientY); if (!k) return; e.preventDefault(); initAudio(); pointers.set(e.pointerId, k); refreshPad(); });
window.addEventListener('pointermove', e => { if (!pointers.has(e.pointerId)) return; const k = padKeyAt(e.clientX, e.clientY); if (k !== pointers.get(e.pointerId)) { pointers.set(e.pointerId, k); refreshPad(); } }, { passive: true });
const liftPtr = e => { if (pointers.delete(e.pointerId)) refreshPad(); };
window.addEventListener('pointerup', liftPtr); window.addEventListener('pointercancel', liftPtr);
window.addEventListener('blur', () => { pointers.clear(); keys.clear(); refreshPad(); });
document.addEventListener('contextmenu', e => { if (game.mode === 'race') e.preventDefault(); });
const KEYMAP = { ArrowLeft: 'left', KeyA: 'left', ArrowRight: 'right', KeyD: 'right', ArrowUp: 'gas', KeyW: 'gas', ArrowDown: 'brake', KeyS: 'brake', Space: 'drift', ShiftLeft: 'nitro', ShiftRight: 'nitro', KeyN: 'nitro' };
window.addEventListener('keydown', e => {
  if (game.mode === 'loading') return;
  const inRace = game.mode === 'race' || game.mode === 'paused';
  if (KEYMAP[e.code] && inRace) { keys.add(KEYMAP[e.code]); e.preventDefault(); initAudio(); }
  if (e.repeat) return;
  if (game.mode === 'menu') {
    if (e.code === 'Enter') { e.preventDefault(); startRace(); }
    else if (e.code === 'ArrowLeft' || e.code === 'ArrowRight' || e.code === 'KeyA' || e.code === 'KeyD') { e.preventDefault(); stepCar(e.code === 'ArrowLeft' || e.code === 'KeyA' ? -1 : 1); }
  } else if (game.mode === 'results') {
    if (e.code === 'Enter') startRace(); else if (e.code === 'Escape') showMenu();
  } else {
    if (e.code === 'KeyC') cycleCam();
    if (e.code === 'KeyR') resetPlayer();
    if (e.code === 'KeyP' || e.code === 'Escape') { if (game.mode === 'race') pause(); else if (game.mode === 'paused') resume(); }
  }
  if (e.code === 'KeyM') setSound(!save.sound);
});
window.addEventListener('keyup', e => { if (KEYMAP[e.code]) keys.delete(KEYMAP[e.code]); });
const down = k => held.has(k) || keys.has(k);

const pad = { prev: [], steer: 0, gas: 0, brake: 0, drift: false, nitro: false, active: false };
function pollGamepad() {
  let list = []; try { list = (navigator.getGamepads && navigator.getGamepads()) || []; } catch (e) { list = []; } // blocked in some embedded pages
  let gp = null; for (const g of list || []) if (g && g.connected) { gp = g; break; }
  if (!gp) { pad.active = false; return; }
  const b = i => gp.buttons[i] ? gp.buttons[i].value || (gp.buttons[i].pressed ? 1 : 0) : 0;
  const pressed = i => b(i) > 0.5, edge = i => pressed(i) && !pad.prev[i];
  const ax = gp.axes[0] || 0, dz = 0.12;
  pad.steer = Math.abs(ax) < dz ? 0 : Math.sign(ax) * (Math.abs(ax) - dz) / (1 - dz);
  if (pressed(14)) pad.steer = -1; if (pressed(15)) pad.steer = 1;
  pad.gas = b(7); pad.brake = b(6); pad.drift = pressed(0); pad.nitro = pressed(1) || pressed(2) || pressed(5);
  const any = pad.gas > 0.05 || pad.brake > 0.05 || Math.abs(pad.steer) > 0 || gp.buttons.some(x => x && x.pressed);
  if (any && !pad.active) { pad.active = true; initAudio(); }
  if (game.mode === 'menu') {
    if (edge(0) || edge(9)) startRace();
    if (edge(14) || edge(4)) stepCar(-1); if (edge(15) || edge(5)) stepCar(1);
  } else if (game.mode === 'results') {
    if (edge(0) || edge(9)) startRace(); else if (edge(1)) showMenu();
  } else if (game.mode === 'race') {
    if (edge(3)) cycleCam(); if (edge(9)) pause(); if (edge(8)) resetPlayer();
  } else if (game.mode === 'paused') {
    if (edge(9) || edge(0)) resume(); else if (edge(1)) showMenu();
  }
  pad.prev = gp.buttons.map((_, i) => pressed(i));
}
function readInput(car) {
  const i = car.input;
  let steer = (down('right') ? 1 : 0) - (down('left') ? 1 : 0);
  if (pad.active && Math.abs(pad.steer) > Math.abs(steer)) steer = pad.steer;
  i.steer = steer;
  i.brake = Math.max(down('brake') ? 1 : 0, pad.active ? pad.brake : 0);
  i.throttle = Math.max(down('gas') ? 1 : 0, pad.active ? pad.gas : 0, save.autoGas && i.brake < 0.1 ? 1 : 0);
  i.drift = down('drift') || (pad.active && pad.drift);
  i.nitro = down('nitro') || (pad.active && pad.nitro);
}

// ---------- camera ----------
const cam = { mode: 0, h: 0, pos: new THREE.Vector3(), vel: new THREE.Vector3(), look: new THREE.Vector3(), shake: 0, orbit: 0, roll: 0, fov: 60 };
const tmpV = new THREE.Vector3();
function cycleCam() { cam.mode = (cam.mode + 1) % 3; }
function setFov(vfov) {
  const a = camera.aspect; let f = vfov;
  if (a < 1) { const hf = 2 * Math.atan(Math.tan(vfov * Math.PI / 360) * 1.45); f = clamp(2 * Math.atan(Math.tan(hf / 2) / a) * 180 / Math.PI, vfov, 100); }
  if (Math.abs(camera.fov - f) > 0.05) { camera.fov = f; camera.updateProjectionMatrix(); }
}
function updateCamera(car, dt, snap) {
  const sp = Math.abs(car.vF), lift = car.spec.body === 'suv' ? 0.12 : 0;
  const velH = Math.hypot(car.vx, car.vz) > 4 && car.vF > 0 ? Math.atan2(car.vx, car.vz) : car.h;
  const targetH = S.wrapAngle(velH + S.wrapAngle(car.h - velH) * 0.55);
  cam.h = snap ? targetH : cam.h + S.wrapAngle(targetH - cam.h) * Math.min(1, dt * 4.5);
  const fx = Math.sin(cam.h), fz = Math.cos(cam.h);
  const speedK = clamp(sp / 70, 0, 1);
  if (cam.mode === 2) { // bonnet
    const hx = Math.sin(car.h), hz = Math.cos(car.h);
    camera.position.set(car.x + hx * 0.55, car.y + 1.2 + lift, car.z + hz * 0.55);
    cam.look.set(car.x + hx * 30, car.y + 0.9 + lift, car.z + hz * 30);
    camera.up.set(0, 1, 0); camera.lookAt(cam.look);
    camera.rotateZ(-car.roll * 0.6);
    setFov(66 + speedK * 12 + (car.nitroOn ? 5 : 0)); return;
  }
  const dist = (cam.mode === 0 ? 5.7 : 9.5) + speedK * 0.9, hgt = (cam.mode === 0 ? 1.65 : 3.1) + lift;
  const tx = car.x - fx * dist, tz = car.z - fz * dist;
  const ty = Math.max(car.y + hgt, height(tx, tz) + 0.9);
  tmpV.set(tx, ty, tz);
  if (snap) { cam.pos.copy(tmpV); cam.vel.set(0, 0, 0); }
  else {
    // critically damped spring for a chase cam with a little lag
    const w = 9, f = tmpV.sub(cam.pos).multiplyScalar(w * w).addScaledVector(cam.vel, -2 * w);
    cam.vel.addScaledVector(f, Math.min(dt, 0.05)); cam.pos.addScaledVector(cam.vel, Math.min(dt, 0.05));
  }
  camera.position.copy(cam.pos);
  const shake = cam.shake + (speedK > 0.6 ? (speedK - 0.6) * 0.035 : 0) + (car.offroad ? 0.02 * speedK : 0);
  if (shake > 0) { camera.position.x += (Math.random() - 0.5) * shake; camera.position.y += (Math.random() - 0.5) * shake; }
  cam.shake = Math.max(0, cam.shake - dt * 1.5);
  cam.look.set(car.x + fx * 4, car.y + 0.95 + lift, car.z + fz * 4);
  camera.up.set(0, 1, 0); camera.lookAt(cam.look);
  cam.roll = lerp(cam.roll, clamp(-car.vL * 0.004 - car.steerS * speedK * 0.02, -0.05, 0.05), Math.min(1, dt * 4));
  camera.rotateZ(cam.roll);
  setFov(58 + speedK * 14 + (car.nitroOn ? 7 : 0));
}

// ---------- minimap ----------
const mapC = $('map'), mg = mapC.getContext('2d');
let mapPath = null;
let minX = Infinity, maxX = -Infinity, minZ = Infinity, maxZ = -Infinity;
for (let i = 0; i < T.N; i++) { minX = Math.min(minX, T.x[i]); maxX = Math.max(maxX, T.x[i]); minZ = Math.min(minZ, T.z[i]); maxZ = Math.max(maxZ, T.z[i]); }
function sizeMap() {
  const r = mapC.getBoundingClientRect(), d = Math.min(2, dpr);
  mapC.width = Math.max(10, r.width * d); mapC.height = Math.max(10, r.height * d);
  const padd = 10 * d;
  const sc = Math.min((mapC.width - padd * 2) / (maxX - minX), (mapC.height - padd * 2) / (maxZ - minZ));
  const mx = x => mapC.width - padd - (maxX - x) * sc - ((mapC.width - padd * 2) - (maxX - minX) * sc) / 2;
  const mz = z => padd + (maxZ - z) * sc + ((mapC.height - padd * 2) - (maxZ - minZ) * sc) / 2;
  mapPath = { mx, mz, d };
}
function drawMap(race) {
  if (!mapPath) return;
  const { mx, mz, d } = mapPath, w = mapC.width, h = mapC.height;
  mg.clearRect(0, 0, w, h);
  mg.fillStyle = 'rgba(10,28,34,.55)'; mg.beginPath(); mg.roundRect ? mg.roundRect(0, 0, w, h, 14 * d) : mg.rect(0, 0, w, h); mg.fill();
  mg.lineJoin = 'round';
  for (const [lw, col] of [[7 * d, 'rgba(255,255,255,.9)'], [4 * d, '#3b4248']]) {
    mg.beginPath();
    for (let i = 0; i <= T.N; i += 4) { const j = i % T.N; i ? mg.lineTo(mx(T.x[j]), mz(T.z[j])) : mg.moveTo(mx(T.x[j]), mz(T.z[j])); }
    mg.closePath(); mg.lineWidth = lw; mg.strokeStyle = col; mg.stroke();
  }
  const s0 = S.pointAt(0, 0); mg.fillStyle = '#fff'; mg.fillRect(mx(s0.x) - 4 * d, mz(s0.z) - 1.5 * d, 8 * d, 3 * d);
  for (const c of race.cars) {
    if (c === race.player) continue;
    mg.fillStyle = c.spec.paint; mg.strokeStyle = '#fff'; mg.lineWidth = 1.5 * d;
    mg.beginPath(); mg.arc(mx(c.x), mz(c.z), 3.6 * d, 0, 7); mg.fill(); mg.stroke();
  }
  const p = race.player;
  mg.save(); mg.translate(mx(p.x), mz(p.z)); mg.rotate(Math.PI - p.h);
  mg.fillStyle = '#ffd23f'; mg.strokeStyle = '#111'; mg.lineWidth = 1.5 * d;
  mg.beginPath(); mg.moveTo(0, 7 * d); mg.lineTo(5 * d, -5 * d); mg.lineTo(-5 * d, -5 * d); mg.closePath(); mg.fill(); mg.stroke(); mg.restore();
}

// ---------- HUD ----------
const fmt = t => { if (!(t > 0)) return '-'; const m = Math.floor(t / 60), s = t - m * 60; return m + ':' + (s < 10 ? '0' : '') + s.toFixed(1); };
const fmt3 = t => { if (!(t > 0)) return '-'; const m = Math.floor(t / 60), s = t - m * 60; return m + ':' + (s < 10 ? '0' : '') + s.toFixed(2); };
let msgT = 0;
function flash(html, secs, warn) { const m = $('msg'); m.innerHTML = html; m.classList.toggle('warn', !!warn); m.style.opacity = 1; msgT = secs; }
function updateHUD(race, dt) {
  const p = race.player;
  $('spd').firstChild.nodeValue = Math.round(Math.abs(p.vF) * 3.6);
  $('gear').textContent = gearOf(p);
  $('rpm').firstChild.style.width = (p.rpm * 100).toFixed(0) + '%';
  $('nos').firstChild.style.width = (p.nitro * 100).toFixed(0) + '%';
  $('pos').textContent = p.place + '/' + race.cars.length;
  $('lap').textContent = Math.min(p.lap, race.laps) + '/' + race.laps;
  $('clock').textContent = fmt(race.state === 'countdown' ? 0 : p.finished ? p.finishTime : race.time);
  $('tLast').textContent = fmt3(p.lastLap);
  $('tBest').textContent = fmt3(p.bestLap);
  if (msgT > 0) { msgT -= dt; if (msgT <= 0) $('msg').style.opacity = 0; }
  if (race.state === 'race' && p.wrongWay > 1.2 && msgT <= 0.1) flash('WRONG WAY<small>Press R or turn round</small>', 0.4, true);
}

// ---------- game state ----------
const game = { mode: 'loading', race: null, cars: [], last: 0, acc: 0, fpsT: 0, fpsN: 0, fps: 60, qT: 0, time: 0, autoChecked: false, menuT: 0 };
function clearCars() { for (const m of game.cars) { scene.remove(m.root); m.dispose(); } game.cars = []; }
function buildCars() {
  clearCars();
  game.cars = game.race.cars.map(c => {
    const m = makeCar(gfx.models, c.spec.id, { q, lodOnly: q.lodOnly || !gfx.models.full, fullOnly: q.fullOnly, lodDist: q.lodDist });
    scene.add(m.root); return m;
  });
  game.race.cars.forEach((c, k) => game.cars[k].update(c, camera.position, 0));
}
function newRace() {
  game.race = S.createRace({ laps: save.laps, player: save.car, difficulty: save.diff, seed: (Math.random() * 1e9) | 0 });
  buildCars();
  if (gfx.skids) gfx.skids.clear();
  $('carname').textContent = game.race.player.spec.name + ' · ' + game.race.player.spec.cls;
}
function resetPlayer() {
  const r = game.race; if (!r || game.mode !== 'race' || r.state !== 'race') return;
  const p = r.player; if (p.resetCool > 0) return;
  const d = p.dist, pt = S.pointAt(p.s, clamp(p.lat, -4, 4));
  p.x = pt.x; p.z = pt.z; p.h = pt.head; p.vx = p.vz = p.vF = p.vL = 0; p.steerS = 0; p.dist = d; p.wrongWay = 0; p.resetCool = 1.5;
  updateCamera(p, 0, true);
}
function showMenu() {
  game.mode = 'menu'; game.menuT = 0;
  $('menu').classList.remove('hidden'); $('hud').classList.add('hidden'); $('pad').classList.add('hidden');
  $('pause').classList.add('hidden'); $('results').classList.add('hidden');
  newRace(); renderMenu();
}
let lastBeep = 3;
function startRace() {
  initAudio();
  if (isTouch) { const el = document.documentElement; try { const pr = el.requestFullscreen && el.requestFullscreen({ navigationUI: 'hide' }); pr && pr.then(() => screen.orientation && screen.orientation.lock && screen.orientation.lock('landscape').catch(() => {})).catch(() => {}); } catch (e) {} }
  $('menu').classList.add('hidden'); $('results').classList.add('hidden'); $('pause').classList.add('hidden');
  $('hud').classList.remove('hidden'); $('pad').classList.toggle('hidden', !isTouch); $('pad').classList.toggle('auto', !isTouch);
  newRace();
  game.mode = 'race'; S.startCountdown(game.race);
  updateCamera(game.race.player, 0, true);
  flash('3', 1); beep(520, 0.18); lastBeep = 3;
}
function pause() { if (game.mode !== 'race') return; game.mode = 'paused'; $('pause').classList.remove('hidden'); if (audio.eg) audio.eg.gain.value = 0; }
function resume() { if (game.mode !== 'paused') return; $('pause').classList.add('hidden'); game.mode = 'race'; game.last = performance.now(); }
function finishScreen() {
  const r = game.race, p = r.player;
  game.mode = 'results';
  const order = r.cars.slice().sort((a, b) => S.projectedTime(r, a) - S.projectedTime(r, b));
  const key = save.car + '|' + r.laps;
  const rec = save.best[key] || {}; let newLap = false, newRec = false;
  if (p.bestLap && (!rec.lap || p.bestLap < rec.lap)) { rec.lap = p.bestLap; newLap = true; }
  if (!rec.race || p.finishTime < rec.race) { rec.race = p.finishTime; newRec = true; }
  save.best[key] = rec; const tb = save.best.track || {}; if (p.bestLap && (!tb.lap || p.bestLap < tb.lap)) { tb.lap = p.bestLap; tb.car = p.spec.name; } save.best.track = tb; persist();
  const place = order.indexOf(p) + 1, ord = ['1st', '2nd', '3rd', '4th', '5th', '6th'][place - 1];
  $('resTitle').textContent = place === 1 ? 'You win!' : 'Finished ' + ord;
  $('resBig').innerHTML = `<div><b>${ord}</b><span>Place</span></div><div><b>${fmt3(p.finishTime)}</b><span>Race time${newRec ? ' · <span class="new">record</span>' : ''}</span></div><div><b>${fmt3(p.bestLap)}</b><span>Best lap${newLap ? ' · <span class="new">record</span>' : ''}</span></div>`;
  $('resBody').innerHTML = order.map((c, k) => {
    const t = S.projectedTime(r, c);
    const shown = c.finished ? fmt3(t) : (k === 0 ? fmt3(t) : '+' + (t - S.projectedTime(r, order[0])).toFixed(1) + 's');
    return `<tr class="${c === p ? 'me' : ''}"><td>${k + 1}</td><td>${c.spec.name}${c === p ? ' (you)' : ''}</td><td>${shown}</td><td>${fmt3(c.bestLap)}</td></tr>`;
  }).join('');
  $('results').classList.remove('hidden'); $('pad').classList.add('hidden');
  if (place === 1) { beep(660, 0.15); setTimeout(() => beep(880, 0.15), 160); setTimeout(() => beep(1320, 0.3), 320); }
}

// ---------- menu ----------
const STATS = { vexa: [0.82, 0.78, 0.8], orin: [0.92, 0.9, 0.66], taiga: [0.62, 0.66, 0.9] };
function stepCar(dir) {
  const k = S.PLAYABLE.indexOf(save.car), n = S.PLAYABLE.length;
  save.car = S.PLAYABLE[(k + dir + n) % n]; persist(); newRace(); renderMenu(); beep(700, 0.05, 0.12);
}
function renderMenu() {
  $('cars').innerHTML = S.PLAYABLE.map(id => {
    const c = S.CARS.find(x => x.id === id), st = STATS[id] || [0.7, 0.7, 0.7];
    return `<button class="car" data-car="${id}" aria-pressed="${save.car === id}"><span class="sw" style="background:${c.paint}"></span><strong>${c.name}</strong><small>${c.cls}</small>` +
      ['Speed', 'Accel', 'Grip'].map((n, k) => `<span class="stat">${n}<i style="--v:${st[k] * 100}%"></i></span>`).join('') + '</button>';
  }).join('');
  $('blurb').textContent = S.CARS.find(c => c.id === save.car).blurb;
  const chips = (row, label, opts, cur, key) => { $(row).innerHTML = `<span>${label}</span>` + opts.map(([v, t]) => `<button class="chip" data-${key}="${v}" aria-pressed="${cur == v}">${t}</button>`).join(''); };
  chips('lapsRow', 'Laps', [[1, '1'], [3, '3'], [5, '5']], save.laps, 'laps');
  chips('diffRow', 'Rivals', [['easy', 'Easy'], ['normal', 'Normal'], ['hard', 'Hard']], save.diff, 'diff');
  chips('gfxRow', 'Graphics', [['auto', 'Auto (' + PRESETS[autoPreset].label + ')'], ...ORDER.map(k => [k, PRESETS[k].label])], save.gfx, 'gfx');
  chips('briRow', 'Brightness', [['dim', 'Dim'], ['normal', 'Normal'], ['bright', 'Bright']], save.bright, 'bri');
  renderOpts();
  const rec = save.best[save.car + '|' + save.laps], tb = save.best.track;
  $('bestline').textContent = (rec && rec.race ? `Your best ${save.laps}-lap race in this car: ${fmt3(rec.race)}. ` : '') + (tb && tb.lap ? `Track best lap: ${fmt3(tb.lap)} (${tb.car}).` : 'No lap record yet.');
  $('gpuline').textContent = 'Graphics: ' + PRESETS[presetKey()].label + (gpuName ? ' · ' + gpuName.replace(/^ANGLE \(|\)$/g, '').replace(/ Direct3D.*$/, '').slice(0, 70) : '');
}
function renderOpts() {
  $('optRow').innerHTML = `<span>Options</span><button class="chip" data-opt="autoGas" aria-pressed="${save.autoGas}">Auto gas</button><button class="chip" data-opt="sound" aria-pressed="${save.sound}">Sound</button>`;
}
function applyPreset() {
  const want = presetKey();
  if (q.label === PRESETS[want].label) { renderMenu(); return; }
  q = qualityFor(want);
  rebuild('Building the world for ' + q.label + '…');
}
function rebuild(msg) {
  const prevMode = game.mode;
  game.mode = 'loading';
  $('loadmsg').textContent = msg; $('load').classList.remove('hidden'); $('loadbar').style.width = '60%';
  setTimeout(async () => {
    try {
      if (!q.lodOnly && !gfx.models.full) gfx.models = await loadCarModels(progress, false);
      buildGraphics();
      $('load').classList.add('hidden');
      game.mode = prevMode === 'loading' ? 'menu' : prevMode;
      if (game.mode === 'menu') { newRace(); renderMenu(); } else buildCars();
      game.qT = 0; game.fpsN = 0; game.fpsT = 0;
    } catch (err) { $('loadmsg').textContent = 'Could not build the world: ' + err.message; console.error(err); }
  }, 40);
}
$('menu').addEventListener('click', e => {
  const b = e.target.closest('button'); if (!b) return;
  initAudio();
  if (b.dataset.car) { save.car = b.dataset.car; persist(); newRace(); renderMenu(); beep(700, 0.05, 0.12); }
  else if (b.dataset.laps) { save.laps = +b.dataset.laps; persist(); renderMenu(); }
  else if (b.dataset.diff) { save.diff = b.dataset.diff; persist(); renderMenu(); }
  else if (b.dataset.gfx) { save.gfx = b.dataset.gfx; persist(); game.autoChecked = true; applyPreset(); }
  else if (b.dataset.bri) { save.bright = b.dataset.bri; persist(); renderer.toneMappingExposure = BRIGHT[save.bright]; renderMenu(); }
  else if (b.dataset.opt === 'autoGas') { save.autoGas = !save.autoGas; persist(); renderOpts(); }
  else if (b.dataset.opt === 'sound') setSound(!save.sound);
  else if (b.id === 'goBtn') startRace();
});
$('camBtn').addEventListener('click', cycleCam);
$('resetBtn').addEventListener('click', resetPlayer);
$('pauseBtn').addEventListener('click', pause);
$('resumeBtn').addEventListener('click', resume);
$('restartBtn').addEventListener('click', startRace);
$('quitBtn').addEventListener('click', showMenu);
$('soundBtn').addEventListener('click', () => setSound(!save.sound));
$('againBtn').addEventListener('click', startRace);
$('menuBtn').addEventListener('click', showMenu);
document.addEventListener('visibilitychange', () => { if (document.hidden) { pause(); if (audio.ctx) audio.ctx.suspend().catch(() => {}); } else if (audio.ctx) audio.ctx.resume().catch(() => {}); });

// ---------- events from the race ----------
function handleEvents(race) {
  for (const e of race.events) {
    if (e.t === 'beep') { if (e.n !== lastBeep) { flash(String(e.n), 1); beep(520, 0.18); lastBeep = e.n; } }
    else if (e.t === 'go') { flash('GO!', 0.9); beep(1040, 0.45, 0.3); }
    else if (e.t === 'lap' && e.car === race.player) {
      const best = e.time <= e.car.bestLap + 1e-6 && e.car.laps.length > 1;
      if (e.car.lap === race.laps) flash('FINAL LAP<small>Lap ' + fmt3(e.time) + (best ? ' · best' : '') + '</small>', 2.2);
      else flash('LAP ' + e.car.lap + '<small>' + fmt3(e.time) + (best ? ' · best lap' : '') + '</small>', 2);
      beep(880, 0.12, 0.2);
    } else if (e.t === 'playerFinish') { flash('FINISH', 2.5); game.finishAt = performance.now() + 2600; }
    else if (e.t === 'bump' && (e.a === race.player || e.b === race.player)) { thump(e.v / 15); cam.shake = Math.min(0.5, e.v / 25); }
  }
  race.events.length = 0;
}

// ---------- tyre effects ----------
function tyreFx(cars, dt) {
  const smoke = gfx.smoke, skids = gfx.skids;
  cars.forEach((c, k) => {
    const near = c === game.race.player || Math.hypot(c.x - camera.position.x, c.z - camera.position.z) < 90;
    const fx = Math.sin(c.h), fz = Math.cos(c.h), rx = -fz, rz = fx; // rx,rz: sideways unit vector
    const sp = Math.abs(c.vF);
    const sliding = (c.drifting && Math.abs(c.vL) > 2.2) || (c.slip > 0.55 && sp > 9);
    const locking = c.braking && sp > 16 && c.input.brake > 0.5;
    for (const sd of [-1, 1]) {
      const wx = c.x - fx * 1.55 + rx * sd * 0.98, wz = c.z - fz * 1.55 + rz * sd * 0.98;
      const key = k * 2 + (sd > 0 ? 1 : 0);
      if ((sliding || locking) && !c.offroad) {
        skids.add(key, wx, c.y + 0.085, wz, rx, rz, 0.13, clamp(0.35 + c.slip * 0.6 + (locking ? 0.25 : 0), 0.2, 0.85));
        if (near && sliding && Math.random() < 0.85) smoke.emit(wx, c.y, wz, c.vx, c.vz, 0.9 + c.slip * 0.7, 0.42, 0xe6e6e6);
      } else skids.end(key);
      if (near && c.offroad && sp > 7 && Math.random() < 0.55) smoke.emit(wx, c.y, wz, c.vx, c.vz, 1.3, 0.35, 0xb39d72);
    }
  });
  skids.flush();
}

// ---------- loop ----------
const DT = 1 / 120;
function frame(now) {
  requestAnimationFrame(frame);
  const dtReal = Math.min(0.1, (now - (game.last || now)) / 1000); game.last = now;
  if (game.mode === 'loading') return;
  const r = game.race; if (!r) return;
  const p = r.player;
  pollGamepad();
  if (game.mode === 'race') {
    readInput(p);
    game.acc += dtReal; let n = 0;
    while (game.acc >= DT && n < 12) {
      if (p.finished) p.ai = true;
      const hitBefore = p.hitWall;
      S.updateRace(r, DT); game.acc -= DT; n++;
      if (p.hitWall > hitBefore + 0.05) { thump(p.hitWall); cam.shake = Math.min(0.6, p.hitWall); }
    }
    if (p.resetCool > 0) p.resetCool -= dtReal;
    handleEvents(r);
    if (game.finishAt && now > game.finishAt) { game.finishAt = 0; finishScreen(); }
    updateCamera(p, dtReal, false);
    updateHUD(r, dtReal);
    if ((game.fpsN & 3) === 0) drawMap(r);
  } else if (game.mode === 'menu') {
    game.menuT += dtReal;
    cam.orbit += dtReal * 0.16;
    const a = cam.orbit, d = 6.4;
    camera.up.set(0, 1, 0);
    camera.position.set(p.x + Math.sin(a + p.h) * d, p.y + 1.35, p.z + Math.cos(a + p.h) * d);
    camera.lookAt(p.x, p.y + 0.6, p.z);
    setFov(42);
  } else if (game.mode === 'results') {
    game.acc += dtReal; let n = 0;
    while (game.acc >= DT && n < 12) { S.updateRace(r, DT); game.acc -= DT; n++; }
    r.events.length = 0;
    cam.orbit += dtReal * 0.25;
    camera.up.set(0, 1, 0);
    camera.position.set(p.x + Math.sin(cam.orbit) * 9, p.y + 2.6, p.z + Math.cos(cam.orbit) * 9);
    camera.lookAt(p.x, p.y + 0.8, p.z);
  }
  const live = game.mode !== 'paused';
  const dtv = live ? dtReal : 0;
  game.time += dtv;
  r.cars.forEach((c, k) => game.cars[k].update(c, camera.position, game.time));
  if (live && game.mode !== 'menu') tyreFx(r.cars, dtv);
  gfx.smoke.update(dtv, renderer.domElement.height / (2 * Math.tan(camera.fov * Math.PI / 360)));
  gfx.world.update(dtv, game.time, p, camera);
  if (live) updateAudio(p, dtReal, game.mode === 'race' && r.state !== 'grid');
  if (gfx.post) {
    const sp = Math.abs(p.vF), racing = game.mode === 'race';
    const blur = racing && cam.mode !== 2 ? clamp((sp - 22) / 45, 0, 1) * 0.85 + (p.nitroOn ? 0.45 : 0) : 0;
    const u = gfx.post.fx.uniforms; u.uBlur.value = lerp(u.uBlur.value, q.blurSamples ? blur : 0, Math.min(1, dtReal * 6));
    gfx.post.render(dtReal);
  } else renderer.render(scene, camera);

  // frame rate, dynamic resolution and the automatic preset check
  game.fpsN++; game.fpsT += dtReal;
  if (game.fpsT > 1) {
    const fps = game.fpsN / game.fpsT; game.fps = fps; game.fpsN = 0; game.fpsT = 0;
    $('fps').textContent = Math.round(fps) + ' FPS · ' + q.label + ' · ' + gfx.pr.toFixed(2) + 'x';
    game.qT++;
    if (game.mode === 'menu' && save.gfx === 'auto' && !game.autoChecked && game.menuT > 3) {
      game.autoChecked = true;
      const k = ORDER.indexOf(autoPreset);
      if (fps < 38 && k > 0) { autoPreset = ORDER[k - 1]; game.autoChecked = false; game.menuT = 0; applyPreset(); return; }
    }
    if (game.qT > 2 && game.mode === 'race') {
      if (fps < 50 && gfx.pr > q.minPR + 0.01) { gfx.pr = Math.max(q.minPR, gfx.pr - 0.15); resize(); game.qT = 0; }
      else if (fps > 70 && gfx.pr < q.maxPR - 0.01 && game.qT > 5) { gfx.pr = Math.min(q.maxPR, gfx.pr + 0.1); resize(); game.qT = 0; }
    }
  }
}

// ---------- boot ----------
const loaded = { lod: 0, full: 0 };
function progress(which, f) {
  loaded[which] = f;
  const t = q.lodOnly ? loaded.lod : loaded.lod * 0.25 + loaded.full * 0.75;
  $('loadbar').style.width = Math.round(10 + t * 60) + '%';
}
window.addEventListener('resize', resize);
window.addEventListener('orientationchange', () => setTimeout(resize, 200));
async function boot() {
  try {
    $('loadmsg').textContent = 'Loading cars…';
    gfx.models = await loadCarModels(progress, !!q.lodOnly);
    $('loadmsg').textContent = 'Building the world (' + q.label + ')…'; $('loadbar').style.width = '75%';
    await new Promise(res => setTimeout(res, 30));
    buildGraphics();
    $('loadbar').style.width = '100%';
    $('soundBtn').textContent = 'Sound: ' + (save.sound ? 'on' : 'off');
    game.mode = 'menu';
    showMenu();
    $('load').classList.add('hidden');
    requestAnimationFrame(frame);
  } catch (err) {
    $('loadmsg').textContent = 'Could not start the game: ' + (err && err.message || err);
    console.error(err);
  }
}
boot();

// test hook
window.__apex = { THREE, game, S, camera, renderer, scene, gfx, get q() { return q; }, PRESETS, detectPreset, setPreset(k) { save.gfx = k; applyPreset(); } };
