// Apex Coast: realistic car models (CC BY 4.0 concept car, see credits) with per-car paint.
import * as THREE from 'three';
import { GLTFLoader } from 'three/addons/loaders/GLTFLoader.js';
import { MeshoptDecoder } from 'three/addons/libs/meshopt_decoder.module.js';

export const LOOKS = {
  vexa:   { paint: 0xc8121f, accent: 0x111214, rim: 0xc9ccd1, metal: 0.55, rough: 0.3 },
  orin:   { paint: 0xff6a00, accent: 0x111214, rim: 0x1a1b1d, metal: 0.5, rough: 0.3 },
  taiga:  { paint: 0x2f5b3a, accent: 0x2a2c2e, rim: 0x55595e, metal: 0.35, rough: 0.42, lift: 0.12, wheel: 1.06 },
  hikari: { paint: 0x1f5fd1, accent: 0xe8e9eb, rim: 0xc9ccd1, metal: 0.6, rough: 0.28 },
  skua:   { paint: 0xf2c014, accent: 0x111214, rim: 0x1a1b1d, metal: 0.45, rough: 0.3 },
  bronte: { paint: 0x16181c, accent: 0x16181c, rim: 0xb8923a, metal: 0.65, rough: 0.26 }
};

export async function loadCarModels(onProgress, useLodOnly) {
  const loader = new GLTFLoader(); loader.setMeshoptDecoder(MeshoptDecoder);
  const load = (name, share) => new Promise((res, rej) => loader.load(new URL('./assets/' + name, import.meta.url).href, g => res(g.scene), e => { if (e.total) onProgress && onProgress(share, e.loaded / e.total); }, rej));
  const lod = await load('car_lod.json', 'lod');
  const full = useLodOnly ? null : await load('car.json', 'full');
  return { full, lod };
}

// shared materials (one set for every car)
let shared = null;
function sharedMats() {
  if (shared) return shared;
  shared = {
    glass: new THREE.MeshPhysicalMaterial({ color: 0x0b0e12, metalness: 0, roughness: 0.03, transparent: true, opacity: 0.55, envMapIntensity: 1.6, clearcoat: 1, clearcoatRoughness: 0.02, depthWrite: false }),
    mirror: new THREE.MeshStandardMaterial({ color: 0xffffff, metalness: 1, roughness: 0.02 }),
    head: new THREE.MeshPhysicalMaterial({ color: 0xffffff, metalness: 0.1, roughness: 0.05, emissive: 0xfff3dd, emissiveIntensity: 0.4, clearcoat: 1 }),
    flame: new THREE.MeshBasicMaterial({ color: 0x66aaff, transparent: true, opacity: 0.85, blending: THREE.AdditiveBlending, depthWrite: false, toneMapped: false }),
    blob: new THREE.MeshBasicMaterial({ map: blobTexture(), transparent: true, depthWrite: false, opacity: 0.75, polygonOffset: true, polygonOffsetFactor: -6, polygonOffsetUnits: -6 })
  };
  return shared;
}
function blobTexture() {
  const s = 64, d = new Uint8Array(s * s * 4);
  for (let y = 0; y < s; y++) for (let x = 0; x < s; x++) {
    const u = (x + 0.5) / s * 2 - 1, v = (y + 0.5) / s * 2 - 1, r = Math.max(Math.abs(u) * 1.0, Math.abs(v) * 1.0);
    const a = Math.pow(Math.max(0, 1 - Math.max(0, (r - 0.55) / 0.45)), 1.6);
    const i = (y * s + x) * 4; d[i] = d[i + 1] = d[i + 2] = 0; d[i + 3] = a * 255;
  }
  const t = new THREE.DataTexture(d, s, s); t.needsUpdate = true; t.magFilter = THREE.LinearFilter; t.minFilter = THREE.LinearFilter;
  return t;
}

function dress(model, look, mats, castShadow) {
  model.traverse(o => {
    if (!o.isMesh) return;
    o.castShadow = castShadow; o.receiveShadow = true;
    const swap = m => {
      const n = m.name || '';
      if (n === 'Paint 1 Carmine') return mats.paint;
      if (n === 'Paint 2 Carmine') return mats.accent;
      if (n === 'Brakelight') return mats.brake;
      if (n === 'Rim1' || n === 'Rim2') return mats.rim;
      if (n === 'Glass') return sharedMats().glass;
      if (n === 'Mirror') return sharedMats().mirror;
      if (n === 'Headlight') return sharedMats().head;
      return m;
    };
    o.material = Array.isArray(o.material) ? o.material.map(swap) : swap(o.material);
    if (o.material === sharedMats().glass) { o.castShadow = false; o.renderOrder = 2; }
  });
}

// Turn the four wheel nodes into steer and spin pivots so the brake pads stay still.
function rigWheels(model, scale) {
  model.updateMatrixWorld(true);
  const wheels = [];
  for (const name of ['WheelFrontL', 'WheelFrontR', 'WheelRearL', 'WheelRearR']) {
    const node = model.getObjectByName(name); if (!node) continue;
    const box = new THREE.Box3().setFromObject(node), c = box.getCenter(new THREE.Vector3());
    const steer = new THREE.Group(); steer.position.copy(c); model.add(steer); steer.rotation.order = 'YXZ';
    const spin = new THREE.Group(); steer.add(spin); spin.scale.setScalar(scale || 1);
    steer.updateMatrixWorld(true);
    for (const ch of [...node.children]) (/BrakePad/.test(ch.name) ? steer : spin).attach(ch);
    wheels.push({ steer, spin, front: name.includes('Front') });
  }
  return wheels;
}

export function makeCar(models, id, opts) {
  const look = LOOKS[id] || LOOKS.vexa, q = opts.q;
  const mats = {
    paint: new THREE.MeshPhysicalMaterial({ color: look.paint, metalness: look.metal, roughness: look.rough, clearcoat: 1, clearcoatRoughness: 0.035, envMapIntensity: 1.25 }),
    accent: new THREE.MeshPhysicalMaterial({ color: look.accent, metalness: 0.4, roughness: 0.35, clearcoat: 0.8, clearcoatRoughness: 0.06 }),
    rim: new THREE.MeshStandardMaterial({ color: look.rim, metalness: 1, roughness: look.rim === 0x1a1b1d ? 0.42 : 0.18 }),
    brake: new THREE.MeshStandardMaterial({ color: 0x3a0306, emissive: 0xff1a12, emissiveIntensity: 0.4, roughness: 0.25, toneMapped: true })
  };
  const root = new THREE.Group(), tilt = new THREE.Group(); root.add(tilt);
  const lift = look.lift || 0;
  const variants = [];
  for (const [key, src] of [['full', models.full], ['lod', models.lod]]) {
    if (!src) continue;
    if (key === 'full' && opts.lodOnly) continue;
    if (key === 'lod' && opts.fullOnly && models.full) continue;
    const model = src.clone(true);
    model.position.set(0, lift, -0.24);
    dress(model, look, mats, !!q.shadow && (key === 'full' || !models.full || opts.lodOnly));
    const wheels = rigWheels(model, look.wheel);
    if (lift) for (const w of wheels) w.steer.position.y -= lift * 0.85;
    tilt.add(model);
    variants.push({ key, model, wheels });
  }
  const flames = [];
  for (const sd of [-0.42, 0.42]) {
    const f = new THREE.Mesh(flameGeo(), sharedMats().flame); f.position.set(sd, 0.32 + lift, -2.2); f.visible = false; tilt.add(f); flames.push(f);
  }
  const blob = new THREE.Mesh(new THREE.PlaneGeometry(2.7, 5.3), sharedMats().blob); blob.rotation.x = -Math.PI / 2; blob.position.y = 0.05; root.add(blob);
  let active = variants[0];
  for (const v of variants) v.model.visible = v === active;
  const tmp = new THREE.Vector3();
  return {
    root, mats, variants,
    update(car, camPos, t) {
      root.position.set(car.x, car.y + 0.07, car.z);
      root.rotation.set(0, car.h, 0);
      tilt.rotation.set(car.pitch, 0, car.roll);
      if (variants.length > 1) {
        const d = tmp.set(car.x, car.y, car.z).distanceTo(camPos), want = d > (opts.lodDist || 32) ? 'lod' : 'full';
        if (active.key !== want) { active.model.visible = false; active = variants.find(v => v.key === want) || active; active.model.visible = true; }
      }
      for (const w of active.wheels) { w.spin.rotation.x = car.wheelSpin; if (w.front) w.steer.rotation.y = -car.steerS * 0.42; }
      const braking = car.braking || car.input.brake > 0.3;
      mats.brake.emissiveIntensity += ((braking ? 9 : 0.5) - mats.brake.emissiveIntensity) * 0.35;
      for (const f of flames) { f.visible = car.nitroOn; if (car.nitroOn) f.scale.set(1, 1, 0.7 + Math.random() * 0.7); }
    },
    dispose() { for (const m of Object.values(mats)) m.dispose(); blob.geometry.dispose(); }
  };
}
let _flameGeo = null;
function flameGeo() { if (!_flameGeo) { _flameGeo = new THREE.ConeGeometry(0.09, 0.6, 10); _flameGeo.rotateX(-Math.PI / 2); _flameGeo.translate(0, 0, -0.3); } return _flameGeo; }
