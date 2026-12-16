// Runs the game modules in Node with a stand-in DOM and WebGL2 context, then plays a race
// through the menu, countdown, race and results, and switches every graphics preset.
// It cannot show pictures, but it runs the game logic, the scene building and three.js render code.
// Run: node --import ./test/register.mjs test/game-smoke.mjs [preset]
import fs from 'node:fs'; import path from 'node:path'; import vm from 'node:vm'; import { fileURLToPath } from 'node:url';
const dir = path.join(path.dirname(fileURLToPath(import.meta.url)), '..');
const errors = [], warnings = [], blocked = [];
const shaderSources = new Map(), programPairs = new Map(); // every shader the game compiles, checked with glslangValidator at the end when it is installed
const origErr = console.error, origWarn = console.warn;
console.error = (...a) => { const s = a.map(String).join(' '); if (/readRenderTargetPixels/.test(s)) return; errors.push(new Error('console.error: ' + s)); };
console.warn = (...a) => { warnings.push(a.map(String).join(' ')); };

// ---- fake WebGL2 ----
const GLC = { VERSION: 7938, SHADING_LANGUAGE_VERSION: 35724, VIEWPORT: 2978, SCISSOR_BOX: 3088, ACTIVE_UNIFORMS: 35718, ACTIVE_ATTRIBUTES: 35721, FRAMEBUFFER_COMPLETE: 36053, COMPILE_STATUS: 35713, LINK_STATUS: 35714, MAX_TEXTURE_SIZE: 3379, MAX_SAMPLES: 36183, RENDERER: 7937 };
let nextC = 1; const glConst = n => (n in GLC) ? GLC[n] : (GLC[n] = 0x9000 + nextC++);
let drawCalls = 0;
const GPU = process.argv[3] || 'ANGLE (NVIDIA, NVIDIA GeForce RTX 3050 Laptop GPU Direct3D11 vs_5_0 ps_5_0, D3D11)';
function makeGL() {
  const methods = {
    getParameter(p) {
      if (p === GLC.VERSION) return 'WebGL 2.0';
      if (p === GLC.SHADING_LANGUAGE_VERSION) return 'WebGL GLSL ES 3.00';
      if (p === GLC.VIEWPORT || p === GLC.SCISSOR_BOX) return new Int32Array([0, 0, 1280, 720]);
      if (p === GLC.MAX_TEXTURE_SIZE) return 32768;
      if (p === GLC.MAX_SAMPLES) return 8;
      if (p === 0x9246 || p === GLC.RENDERER) return GPU;
      return 16;
    },
    getShaderPrecisionFormat: () => ({ precision: 23, rangeMin: 127, rangeMax: 127 }),
    getExtension: name => name === 'WEBGL_debug_renderer_info' ? { UNMASKED_RENDERER_WEBGL: 0x9246, UNMASKED_VENDOR_WEBGL: 0x9245 } : new Proxy({}, { get: (t, k) => typeof k === 'string' && /^[A-Z0-9_]+$/.test(k) ? glConst(k) : () => ({}) }),
    getSupportedExtensions: () => ['EXT_color_buffer_float', 'EXT_texture_filter_anisotropic', 'WEBGL_debug_renderer_info'],
    getContextAttributes: () => ({ alpha: true, antialias: false, depth: true, stencil: false, premultipliedAlpha: true, preserveDrawingBuffer: false, powerPreference: 'high-performance', failIfMajorPerformanceCaveat: false }),
    getShaderParameter: () => true,
    createShader: type => ({ stage: type === glConst('VERTEX_SHADER') ? 'vert' : 'frag' }),
    shaderSource: (sh, src) => { sh.src = src; shaderSources.set(src, sh.stage); },
    createProgram: () => ({ shaders: [] }),
    attachShader: (pr, sh) => { pr.shaders.push(sh); },
    linkProgram: pr => { const v = pr.shaders.find(x => x.stage === 'vert'), f = pr.shaders.find(x => x.stage === 'frag'); if (v && f) programPairs.set(v.src + '\u0000' + f.src, [v.src, f.src]); },
    getProgramParameter: (prog, p) => (p === GLC.ACTIVE_UNIFORMS || p === GLC.ACTIVE_ATTRIBUTES) ? 0 : true,
    getShaderInfoLog: () => '', getProgramInfoLog: () => '',
    getAttribLocation: () => 0, getUniformLocation: () => ({}), getUniformBlockIndex: () => 0,
    isContextLost: () => false, checkFramebufferStatus: () => GLC.FRAMEBUFFER_COMPLETE,
    getInternalformatParameter: () => new Int32Array([4, 8]),
    drawElements: () => { drawCalls++; }, drawArrays: () => { drawCalls++; }, drawElementsInstanced: () => { drawCalls++; }, drawArraysInstanced: () => { drawCalls++; },
    clientWaitSync: () => 0x911A, fenceSync: () => ({}),
  };
  return new Proxy({}, {
    get(t, k) {
      if (typeof k !== 'string') return undefined;
      if (k in methods) return methods[k];
      if (/^[A-Z0-9_]+$/.test(k)) return glConst(k);
      if (k === 'canvas') return t.canvas;
      if (k === 'drawingBufferWidth') return 1280; if (k === 'drawingBufferHeight') return 720;
      if (k.startsWith('create')) return () => ({});
      return () => undefined;
    }
  });
}
const ctx2d = () => new Proxy({ canvas: null }, {
  get(t, k) {
    if (k === 'createRadialGradient' || k === 'createLinearGradient') return () => ({ addColorStop() {} });
    if (k === 'measureText') return () => ({ width: 10 });
    if (k === 'getImageData') return (x, y, w, h) => ({ data: new Uint8ClampedArray(w * h * 4), width: w, height: h });
    if (k === 'createImageData') return (w, h) => ({ data: new Uint8ClampedArray(w * h * 4), width: w, height: h });
    if (k in t) return t[k];
    return () => {};
  },
  set(t, k, v) { t[k] = v; return true; }
});

// ---- fake DOM ----
function addL(obj) {
  obj._l = {};
  obj.addEventListener = (type, fn) => { (obj._l[type] = obj._l[type] || []).push(fn); };
  obj.removeEventListener = () => {};
  obj.dispatch = (type, ev) => (obj._l[type] || []).forEach(fn => { try { fn(ev); } catch (e) { errors.push(e); } });
}
const els = {};
function makeEl(id) {
  const el = { id, style: {}, dataset: {}, textContent: '', innerHTML: '', width: 300, height: 150, nodeName: 'CANVAS' };
  const cls = new Set();
  el.classList = { add: c => cls.add(c), remove: c => cls.delete(c), toggle: (c, on) => { if (on === undefined ? !cls.has(c) : on) cls.add(c); else cls.delete(c); }, contains: c => cls.has(c) };
  el.firstChild = id === 'spd' ? { nodeValue: '0' } : { style: {} };
  el.closest = sel => (sel === 'button' && el.tag === 'button') ? el : (sel === '[data-k]' && el.dataset.k ? el : null);
  el.getBoundingClientRect = () => ({ width: 150, height: 110, left: 0, top: 0 });
  el.getContext = t => t === '2d' ? ctx2d() : (el._gl = el._gl || makeGL());
  el.setAttribute = () => {}; el.getAttribute = () => null; el.toDataURL = () => 'data:,';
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
let rafQ = [], clock = 0;
const store = {};
if (process.argv[2]) store['apexcoast.web.v1'] = JSON.stringify({ gfx: process.argv[2] });
const pads = [null];
Object.assign(globalThis, {
  window: globalThis, document, self: globalThis,
  innerWidth: 1280, innerHeight: 720, devicePixelRatio: 1,
  matchMedia: m => ({ matches: /fine|hover/.test(m) }),
  localStorage: { getItem: k => store[k] || null, setItem: (k, v) => { store[k] = String(v); } },
  requestAnimationFrame: fn => { rafQ.push(fn); return rafQ.length; },
  cancelAnimationFrame: () => {},
  screen: {},
  // The game page blocks data: and blob: URLs and WebAssembly, so the stand-in browser does too.
  Image: class { set src(v) { setTimeout(() => { if (/^(data|blob):/.test(String(v))) { blocked.push('image ' + String(v).slice(0, 30)); this.onerror && this.onerror(new Error('blocked')); } else { this.width = this.height = 1; this.onload && this.onload(); } }, 0); } },
  createImageBitmap: async (src) => { if (!(src instanceof Blob)) throw new Error('createImageBitmap stand-in only takes Blobs'); const b = new Uint8Array(await src.arrayBuffer()); if (b.length < 12) throw new Error('empty image'); return { width: 4, height: 4, close() {}, fromBytes: true, type: src.type }; },
  ProgressEvent: class ProgressEvent { constructor(type, o = {}) { this.type = type; Object.assign(this, o); } },
});
Object.defineProperty(globalThis, 'navigator', { value: { userAgent: 'Mozilla/5.0 Chrome/131', getGamepads: () => pads }, configurable: true });
globalThis.performance.now = () => clock;
addL(globalThis);
const realFetch = globalThis.fetch;
URL.createObjectURL = () => { blocked.push('createObjectURL'); throw new Error('blob: URLs are blocked on the game page'); };
for (const fn of ['compile', 'instantiate', 'compileStreaming', 'instantiateStreaming']) { // flag WebAssembly use by game code
  const orig = WebAssembly[fn]; WebAssembly[fn] = function (...a) { if ((new Error().stack || '').split('\n').slice(2).some(l => l.includes(dir) && !l.includes('/test/'))) { blocked.push('WebAssembly.' + fn); return Promise.reject(new Error('WebAssembly is blocked on the game page')); } return orig.apply(this, a); };
}
globalThis.fetch = async (url, opts) => {
  const u = typeof url === 'string' ? url : (url.url || String(url));
  if (process.env.FAIL_FULL && u.endsWith('/car.json')) return new Response('nope', { status: 404 });
  if (u.startsWith('file:')) { const b = fs.readFileSync(fileURLToPath(u)); return new Response(b, { status: 200, headers: { 'content-length': String(b.length) } }); }
  if (/^(data|blob):/.test(u)) { blocked.push('fetch ' + u.slice(0, 40)); throw new TypeError('Failed to fetch (blocked by the page: ' + u.slice(0, 30) + ')'); }
  throw new Error('unexpected fetch ' + u);
};
vm.runInThisContext(fs.readFileSync(path.join(dir, 'sim.js'), 'utf8'), { filename: 'sim.js' });

const t0 = Date.now();
await import(path.join(dir, 'game.js'));
const step = ms => { clock += ms; const q = rafQ; rafQ = []; q.forEach(fn => { try { fn(clock); } catch (e) { errors.push(e); } }); };
const wait = ms => new Promise(r => setTimeout(r, ms));
async function until(fn, label, max = 30000) { const s = Date.now(); while (!fn()) { if (Date.now() - s > max) throw new Error('timed out waiting for ' + label + ' | load msg: ' + els.loadmsg.textContent); await wait(20); } }
function click(id, data) { const el = document.getElementById(id); el.tag = 'button'; el.dataset = Object.assign({}, data || {}); (els.menu._l.click || []).concat(el._l.click || []).forEach(fn => { try { fn({ target: el }); } catch (e) { errors.push(e); } }); }
const key = (type, code) => globalThis.dispatch(type, { code, preventDefault() {}, repeat: false });
const A = () => globalThis.__apex;

try {
  await until(() => A() && A().game.mode === 'menu', 'boot');
  const a = A();
  console.log('booted in', ((Date.now() - t0) / 1000).toFixed(1), 's | preset', a.q.label, '| GPU detect:', a.detectPreset(), '| load hidden:', els.load.classList.contains('hidden'));
  { // the car models must come with their textures, decoded from the model bytes
    const maps = new Set(); let carMeshes = 0;
    a.scene.traverse(o => { if (!o.isMesh) return; const ms = Array.isArray(o.material) ? o.material : [o.material];
      for (const m of ms) for (const k of ['map', 'normalMap', 'roughnessMap', 'metalnessMap', 'emissiveMap']) if (m && m[k] && m[k].image && m[k].image.fromBytes) maps.add(m[k].image); });
    a.scene.traverse(o => { if (o.isMesh && /Wheel|Body|Paint|Rim/i.test((o.parent && o.parent.name || '') + o.name)) carMeshes++; });
    { const THREE = a.THREE; const names = {}; a.scene.updateMatrixWorld(true);
      a.scene.traverse(o => { if (/^Wheel(Front|Rear)[LR]$/.test(o.name) && !names[o.name]) { const p = o.getWorldPosition(new THREE.Vector3()); const car = (() => { let r = o; while (r.parent && r.parent !== a.scene) r = r.parent; return r; })(); const c = p.clone().sub(car.position).applyAxisAngle(new THREE.Vector3(0, 1, 0), -car.rotation.y); names[o.name] = c.toArray().map(v => v.toFixed(2)).join(','); } });
      console.log('first car wheel offsets:', JSON.stringify(names));
      const box = new THREE.Box3(); let root = null; a.scene.traverse(o => { if (!root && /^Wheel/.test(o.name)) { root = o; while (root.parent && root.parent !== a.scene) root = root.parent; } });
      box.setFromObject(root); const sz = box.getSize(new THREE.Vector3()); console.log('first car size (w,h,l):', sz.toArray().map(v => v.toFixed(2)).join(', '));
      if (sz.z < 3.5 || sz.z > 6 || sz.y < 0.9 || sz.y > 2) errors.push(new Error('car size looks wrong'));
    }
    console.log('car textures decoded from model bytes:', maps.size, '| car meshes:', carMeshes, '| detailed model:', !!a.gfx.models.full);
    if (process.env.FAIL_FULL && a.gfx.models.full) errors.push(new Error('detailed model should have failed in this run'));
    if (maps.size < 3) errors.push(new Error('car textures did not load (' + maps.size + ')'));
    if (els.loadmsg.textContent.includes('Could not')) errors.push(new Error('load message shows an error: ' + els.loadmsg.textContent));
  }
  console.log('gpu line:', els.gpuline.textContent, '| gfx chips:', (els.gfxRow.innerHTML.match(/data-gfx/g) || []).length);
  drawCalls = 0; for (let i = 0; i < 30; i++) step(16.7);
  let info = a.renderer.info.render; console.log('menu frames ok | draw calls/frame ~', Math.round(drawCalls / 30), '| scene children', a.scene.children.length);
  // pick cars and options with keyboard and clicks
  key('keydown', 'ArrowRight'); console.log('car after Right:', JSON.parse(store['apexcoast.web.v1']).car);
  key('keydown', 'ArrowLeft');
  click('x1', { laps: '1' }); click('x2', { diff: 'hard' }); click('x3', { bri: 'bright' });
  console.log('exposure now', a.renderer.toneMappingExposure, '| saved', store['apexcoast.web.v1']);
  key('keydown', 'Enter');
  console.log('race started:', a.game.mode, a.game.race.state, '| pad hidden on laptop', els.pad.classList.contains('hidden'));
  key('keydown', 'ArrowUp');
  for (let i = 0; i < 60 * 3; i++) step(16.7);
  console.log('after countdown:', a.game.race.state, '| msg', els.msg.innerHTML);
  for (let i = 0; i < 60 * 4; i++) step(16.7);
  console.log('4 s in: speed', els.spd.firstChild.nodeValue, 'km/h, gear', els.gear.textContent, '| pos', els.pos.textContent, '| blur', a.gfx.post ? a.gfx.post.fx.uniforms.uBlur.value.toFixed(2) : 'n/a');
  key('keydown', 'ArrowLeft'); key('keydown', 'Space'); for (let i = 0; i < 60; i++) step(16.7); key('keyup', 'ArrowLeft'); key('keyup', 'Space');
  key('keydown', 'ShiftLeft'); for (let i = 0; i < 30; i++) step(16.7); key('keyup', 'ShiftLeft');
  for (const k of ['KeyC', 'KeyC', 'KeyC']) { key('keydown', k); step(16.7); }
  key('keydown', 'KeyR'); step(16.7);
  key('keyup', 'ArrowUp');
  // gamepad: right trigger gas, stick steer, Y camera, Start pause and resume
  const btn = v => ({ value: v, pressed: v > 0.5 });
  const gp = { connected: true, axes: [0.6, 0], buttons: Array.from({ length: 17 }, () => btn(0)) };
  pads[0] = gp; gp.buttons[7] = btn(1); for (let i = 0; i < 40; i++) step(16.7);
  console.log('gamepad driving: throttle', a.game.race.player.input.throttle, 'steer', a.game.race.player.input.steer.toFixed(2));
  gp.buttons[9] = btn(1); step(16.7); console.log('Start pressed ->', a.game.mode); gp.buttons[9] = btn(0); step(16.7); gp.buttons[9] = btn(1); step(16.7); console.log('Start again ->', a.game.mode); gp.buttons[9] = btn(0); gp.buttons[7] = btn(0); gp.axes[0] = 0; step(16.7);
  pads[0] = null;
  console.log('skid quads written:', a.gfx.skids.mesh.geometry.attributes.color.array.some(v => v > 0), '| smoke alive:', a.gfx.smoke.points.geometry.attributes.aAlpha.array.some(v => v > 0));
  // let the computer finish the race
  const p = a.game.race.player; p.ai = true; p.aiSkill = 0.97;
  let frames = 0; while (a.game.mode === 'race' && frames < 60 * 300) { step(16.7); frames++; }
  console.log('race over after', (frames / 60).toFixed(0), 's | mode', a.game.mode, '| title', els.resTitle.textContent, '| rows', (els.resBody.innerHTML.match(/<tr/g) || []).length);
  for (let i = 0; i < 30; i++) step(16.7);
  key('keydown', 'Escape'); for (let i = 0; i < 5; i++) step(16.7);
  console.log('back to menu:', a.game.mode, '| fps label', els.fps.textContent);
  // switch every preset at runtime
  if (!process.argv[2]) for (const k of ['low', 'ultra', 'medium', 'high', 'auto']) {
    const s = Date.now();
    click('x1', { gfx: k });
    await until(() => a.game.mode === 'menu', 'rebuild ' + k, 120000);
    drawCalls = 0; for (let i = 0; i < 10; i++) step(16.7);
    console.log('preset', k.padEnd(6), '->', a.q.label.padEnd(6), 'built in', ((Date.now() - s) / 1000).toFixed(1), 's | draws/frame', Math.round(drawCalls / 10), '| post', !!a.gfx.post, '| msaa', a.q.msaa, '| shadow', a.q.shadow);
  }
  key('keydown', 'Enter'); for (let i = 0; i < 60 * 6; i++) step(16.7);
  console.log('second race running:', a.game.mode, a.game.race.state);
} catch (e) { errors.push(e); }
const uniq = [...new Set(warnings)].slice(0, 8);
if (uniq.length) console.log('warnings:', uniq.join(' || '));
{ // check every generated shader with the official GLSL validator, like a GPU driver would
  const { execFileSync } = await import('node:child_process'); const os = await import('node:os');
  let have = true; try { execFileSync('glslangValidator', ['--version'], { stdio: 'ignore' }); } catch (e) { have = false; }
  if (!have) console.log('shader check skipped: glslangValidator not installed');
  else {
    const tmp = fs.mkdtempSync(path.join(os.tmpdir(), 'apex-shaders-')); let n = 0, bad = 0;
    for (const [src, stage] of shaderSources) {
      const f = path.join(tmp, 's' + (n++) + '.' + stage); fs.writeFileSync(f, src.replace(/\baverage\s*\(/g, 'average_(')); // three's average() clashes with a newer glslang built-in; browsers accept it
      try { execFileSync('glslangValidator', [f], { stdio: 'pipe' }); }
      catch (e) { bad++; const out = String(e.stdout || '') + String(e.stderr || ''); errors.push(new Error('shader ' + f + ' failed:\n' + out.split('\n').filter(l => /ERROR/.test(l)).slice(0, 6).join('\n'))); }
    }
    console.log('shaders checked with glslangValidator:', n, '| failed:', bad);
    let pn = 0, pbad = 0; const fix = t => t.replace(/\baverage\s*\(/g, 'average_(');
    for (const [, [vs, fsrc]] of programPairs) {
      const d = path.join(tmp, 'p' + (pn++)); fs.mkdirSync(d); fs.writeFileSync(path.join(d, 'a.vert'), fix(vs)); fs.writeFileSync(path.join(d, 'a.frag'), fix(fsrc));
      try { execFileSync('glslangValidator', ['-l', path.join(d, 'a.vert'), path.join(d, 'a.frag')], { stdio: 'pipe' }); }
      catch (e) { pbad++; const out = String(e.stdout || '') + String(e.stderr || ''); errors.push(new Error('program ' + d + ' failed to link:\n' + out.split('\n').filter(l => /ERROR/.test(l)).slice(0, 6).join('\n'))); }
    }
    console.log('shader programs linked with glslangValidator:', pn, '| failed:', pbad);
  }
}
console.log('blocked by page rules:', blocked.length ? blocked.join(', ') : 'nothing');
if (blocked.length) errors.push(new Error('something used a blocked URL or feature'));
console.log(errors.length ? 'ERRORS:\n' + errors.slice(0, 10).map(e => e.stack || e).join('\n') : 'no errors');
process.exit(errors.length ? 1 : 0);
