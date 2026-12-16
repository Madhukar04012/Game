// Runs game.js in Node with a stand-in DOM and a stand-in WebGL context, then
// plays a full race through the menu, the countdown, the race and the results.
// It cannot show pictures, but it runs every line of game logic and three.js scene code.
const fs = require('fs'), vm = require('vm'), path = require('path');
const dir = path.join(__dirname, '..');
const errors = [];

// ---- fake WebGL ----
const GLC = { VERSION: 7938, SHADING_LANGUAGE_VERSION: 35724, VIEWPORT: 2978, SCISSOR_BOX: 3088, ACTIVE_UNIFORMS: 35718, ACTIVE_ATTRIBUTES: 35721, FRAMEBUFFER_COMPLETE: 36053, COMPILE_STATUS: 35713, LINK_STATUS: 35714 }; let nextC = 1;
function glConst(name) { if (!(name in GLC)) GLC[name] = 0x1000 + nextC++; return GLC[name]; }
function makeGL() {
  const target = {};
  const methods = {
    getParameter(p) {
      if (p === glConst('VERSION')) return 'WebGL 1.0';
      if (p === glConst('SHADING_LANGUAGE_VERSION')) return 'WebGL GLSL ES 1.0';
      if (p === glConst('VIEWPORT') || p === glConst('SCISSOR_BOX')) return new Int32Array([0, 0, 300, 150]);
      return 16;
    },
    getShaderPrecisionFormat: () => ({ precision: 23, rangeMin: 127, rangeMax: 127 }),
    getExtension: () => new Proxy({}, { get: (t, k) => typeof k === 'string' && /^[A-Z0-9_]+$/.test(k) ? glConst(k) : () => ({}) }),
    getSupportedExtensions: () => [],
    getContextAttributes: () => ({ alpha: true, antialias: false, depth: true, stencil: true, premultipliedAlpha: true, preserveDrawingBuffer: false, powerPreference: 'default', failIfMajorPerformanceCaveat: false }),
    getShaderParameter: () => true,
    getProgramParameter: (prog, p) => (p === glConst('ACTIVE_UNIFORMS') || p === glConst('ACTIVE_ATTRIBUTES')) ? 0 : true,
    getShaderInfoLog: () => '', getProgramInfoLog: () => '',
    getAttribLocation: () => 0, getUniformLocation: () => ({}),
    isContextLost: () => false, checkFramebufferStatus: () => glConst('FRAMEBUFFER_COMPLETE'),
  };
  return new Proxy(target, {
    get(t, k) {
      if (typeof k !== 'string') return undefined;
      if (k in methods) return methods[k];
      if (/^[A-Z0-9_]+$/.test(k)) return glConst(k);
      if (k === 'canvas') return t.canvas;
      if (k.startsWith('create')) return () => ({});
      return () => undefined;
    }
  });
}
const ctx2d = () => new Proxy({ canvas: null }, {
  get(t, k) {
    if (k === 'createRadialGradient' || k === 'createLinearGradient') return () => ({ addColorStop() {} });
    if (k === 'measureText') return () => ({ width: 10 });
    if (k === 'roundRect') return undefined; // exercise the fallback path
    if (k in t) return t[k];
    return () => {};
  },
  set(t, k, v) { t[k] = v; return true; }
});

// ---- fake DOM ----
const listeners = {};
function addL(obj) {
  obj._l = {};
  obj.addEventListener = (type, fn) => { (obj._l[type] = obj._l[type] || []).push(fn); };
  obj.removeEventListener = () => {};
  obj.dispatch = (type, ev) => (obj._l[type] || []).forEach(fn => { try { fn(ev); } catch (e) { errors.push(e); } });
}
const els = {};
function makeEl(id) {
  const el = { id, style: {}, dataset: {}, textContent: '', innerHTML: '', width: 300, height: 150 };
  const cls = new Set();
  el.classList = { add: c => cls.add(c), remove: c => cls.delete(c), toggle: (c, on) => { if (on === undefined ? !cls.has(c) : on) cls.add(c); else cls.delete(c); }, contains: c => cls.has(c) };
  el.firstChild = id === 'spd' ? { nodeValue: '0' } : { style: {} };
  el.closest = sel => (sel === 'button' && el.tag === 'button') ? el : (sel === '[data-k]' && el.dataset.k ? el : null);
  el.getBoundingClientRect = () => ({ width: 150, height: 110, left: 0, top: 0 });
  el.getContext = t => t === '2d' ? ctx2d() : (el._gl = el._gl || makeGL());
  el.setAttribute = () => {}; el.getAttribute = () => null;
  addL(el);
  return el;
}
const document = {
  getElementById: id => els[id] || (els[id] = makeEl(id)),
  createElement: t => makeEl('new-' + t),
  createElementNS: (ns, t) => makeEl('new-' + t),
  querySelectorAll: () => [],
  elementFromPoint: () => null,
  documentElement: makeEl('html'),
  hidden: false,
};
addL(document);
let rafQ = [];
const store = {};
const window = {
  innerWidth: 844, innerHeight: 390, devicePixelRatio: 3,
  matchMedia: () => ({ matches: true }),
  localStorage: { getItem: k => store[k] || null, setItem: (k, v) => { store[k] = String(v); } },
  requestAnimationFrame: fn => { rafQ.push(fn); return rafQ.length; },
  cancelAnimationFrame: () => {},
  setTimeout: (fn, ms) => setTimeout(() => { try { fn(); } catch (e) { errors.push(e); } }, 0),
  performance: { now: () => clock },
  navigator: { userAgent: 'node' }, screen: {},
  console,
};
addL(window);
let clock = 0;
Object.assign(window, { window, document, self: window, globalThis: window, Math, Date, JSON, Object, Array, Float32Array, Int32Array, Uint8Array, Uint16Array, Uint32Array, Int8Array, Int16Array, Uint8ClampedArray, Float64Array, Map, Set, WeakMap, Proxy, Promise, Symbol, Error, TypeError, Number, String, Boolean, RegExp, isFinite, isNaN, parseFloat, parseInt, ArrayBuffer, DataView, localStorage: window.localStorage });
const ctx = vm.createContext(window);
for (const f of ['three.min.js', 'sim.js', 'game.js']) vm.runInContext(fs.readFileSync(path.join(dir, f), 'utf8'), ctx, { filename: f });

function step(ms) { clock += ms; const q = rafQ; rafQ = []; q.forEach(fn => { try { fn(clock); } catch (e) { errors.push(e); } }); }
function click(id, data) { const el = document.getElementById(id); el.tag = 'button'; if (data) Object.assign(el.dataset, data); (els.menu._l.click || []).concat(el._l.click || []).forEach(fn => { try { fn({ target: el }); } catch (e) { errors.push(e); } }); }
const key = (type, code) => window.dispatch(type, { code, preventDefault() {}, repeat: false });

setTimeout(() => {
  try {
    const A = window.__apex;
    if (!A) throw new Error('game did not boot: ' + els.loadmsg.textContent);
    console.log('booted; load screen hidden:', els.load.classList.contains('hidden'), '| mode', A.game.mode, '| scene objects', A.scene.children.length);
    for (let i = 0; i < 30; i++) step(16.7);
    console.log('menu cars html length', els.cars.innerHTML.length, '| blurb:', els.blurb.textContent);
    // pick the off-roader, 1 lap, then back to the coupe and 3 laps
    click('x1', { car: 'taiga' }); click('x2', { laps: '1' }); click('x3', { diff: 'hard' });
    console.log('after picks:', JSON.parse(store['apexcoast.web.v1']));
    click('x1', { car: 'vexa' }); click('x2', { laps: '2' });
    els.x2.dataset = {}; els.x3.dataset = {};
    click('goBtn');
    console.log('race started:', A.game.mode, A.game.race.state, '| hud hidden', els.hud.classList.contains('hidden'));
    // countdown with gas held: car must not move
    key('keydown', 'ArrowUp');
    for (let i = 0; i < 60 * 3; i++) step(16.7);
    const p = A.game.race.player;
    console.log('after 3 s:', A.game.race.state, '| msg', els.msg.innerHTML, '| speed', els.spd.firstChild.nodeValue);
    for (let i = 0; i < 60 * 4; i++) step(16.7);
    console.log('4 s into the race: speed shown', els.spd.firstChild.nodeValue, 'km/h, gear', els.gear.textContent, '| pos', els.pos.textContent, '| lap', els.lap.textContent, '| clock', els.clock.textContent);
    // steer a bit, drift, nitro, camera, reset, pause/resume
    key('keydown', 'ArrowLeft'); for (let i = 0; i < 30; i++) step(16.7); key('keyup', 'ArrowLeft');
    key('keydown', 'Space'); key('keydown', 'ShiftLeft'); for (let i = 0; i < 30; i++) step(16.7); key('keyup', 'Space'); key('keyup', 'ShiftLeft');
    key('keydown', 'KeyC'); step(16.7); key('keydown', 'KeyC'); step(16.7); key('keydown', 'KeyC'); step(16.7);
    key('keydown', 'KeyR'); step(16.7);
    key('keydown', 'KeyP'); console.log('paused:', A.game.mode); for (let i = 0; i < 20; i++) step(16.7); key('keydown', 'Escape'); console.log('resumed:', A.game.mode);
    // let the computer drive the player's car to the finish
    key('keyup', 'ArrowUp');
    p.ai = true; p.aiSkill = 0.97;
    let frames = 0;
    while (A.game.mode === 'race' && frames < 60 * 400) { step(16.7); frames++; }
    console.log('race over after', (frames / 60).toFixed(0), 's of frames | mode', A.game.mode);
    console.log('results title:', els.resTitle.textContent, A.game.race.cars.map(c => c.spec.name + ' ' + (c.finished ? c.finishTime.toFixed(1) : 'running ' + c.dist.toFixed(0))).join(', '));
    console.log('results rows:', (els.resBody.innerHTML.match(/<tr/g) || []).length, '| big:', els.resBig.innerHTML.replace(/<[^>]+>/g, ' ').replace(/\s+/g, ' '));
    console.log('fps label:', els.fps.textContent, '| saved best:', JSON.stringify(JSON.parse(store['apexcoast.web.v1']).best));
    for (let i = 0; i < 60; i++) step(16.7);
    // race again, then back to the menu
    els.againBtn.dispatch('click', {}); for (let i = 0; i < 30; i++) step(16.7);
    console.log('again:', A.game.mode, A.game.race.state);
    els.pauseBtn.dispatch('click', {}); els.quitBtn.dispatch('click', {}); for (let i = 0; i < 10; i++) step(16.7);
    console.log('quit to menu:', A.game.mode, '| best line:', els.bestline.textContent);
  } catch (e) { errors.push(e); }
  console.log(errors.length ? 'ERRORS:\n' + errors.map(e => e.stack || e).join('\n') : 'no errors');
}, 50);
