// Apex Coast: tyre smoke, skid marks and the post-processing chain.
import * as THREE from 'three';
import { EffectComposer } from 'three/addons/postprocessing/EffectComposer.js';
import { RenderPass } from 'three/addons/postprocessing/RenderPass.js';
import { ShaderPass } from 'three/addons/postprocessing/ShaderPass.js';
import { UnrealBloomPass } from 'three/addons/postprocessing/UnrealBloomPass.js';
import { OutputPass } from 'three/addons/postprocessing/OutputPass.js';
import { SMAAPass } from 'three/addons/postprocessing/SMAAPass.js';
import { GTAOPass } from 'three/addons/postprocessing/GTAOPass.js';
import { smokeTexture } from './textures.js';

// ---------- tyre smoke: one Points draw call ----------
export function makeSmoke(scene, max) {
  const pos = new Float32Array(max * 3), size = new Float32Array(max), alpha = new Float32Array(max), col = new Float32Array(max * 3);
  const g = new THREE.BufferGeometry();
  g.setAttribute('position', new THREE.BufferAttribute(pos, 3).setUsage(THREE.DynamicDrawUsage));
  g.setAttribute('aSize', new THREE.BufferAttribute(size, 1).setUsage(THREE.DynamicDrawUsage));
  g.setAttribute('aAlpha', new THREE.BufferAttribute(alpha, 1).setUsage(THREE.DynamicDrawUsage));
  g.setAttribute('aColor', new THREE.BufferAttribute(col, 3).setUsage(THREE.DynamicDrawUsage));
  const tex = smokeTexture();
  const m = new THREE.ShaderMaterial({
    transparent: true, depthWrite: false, fog: true,
    uniforms: THREE.UniformsUtils.merge([THREE.UniformsLib.fog, { uMap: { value: null }, uScale: { value: 600 } }]),
    vertexShader: `attribute float aSize; attribute float aAlpha; attribute vec3 aColor; uniform float uScale; varying float vA; varying vec3 vC;
      #include <fog_pars_vertex>
      void main(){ vA = aAlpha; vC = aColor; vec4 mvPosition = modelViewMatrix * vec4(position, 1.0); gl_PointSize = aSize * uScale / max(-mvPosition.z, 0.5); gl_Position = projectionMatrix * mvPosition;
      #include <fog_vertex>
      }`,
    fragmentShader: `uniform sampler2D uMap; varying float vA; varying vec3 vC;
      #include <fog_pars_fragment>
      void main(){ vec4 t = texture2D(uMap, gl_PointCoord); gl_FragColor = vec4(vC, t.a * vA); if (gl_FragColor.a < 0.004) discard;
      #include <fog_fragment>
      }`
  });
  m.uniforms.uMap.value = tex;
  const pts = new THREE.Points(g, m); pts.frustumCulled = false; pts.renderOrder = 3; scene.add(pts);
  const P = []; for (let i = 0; i < max; i++) P.push({ life: 0, max: 1, x: 0, y: 0, z: 0, vx: 0, vy: 0, vz: 0, s0: 1, grow: 1, a0: 0.5, r: 1, g: 1, b: 1 });
  let next = 0;
  return {
    points: pts,
    emit(x, y, z, vx, vz, s, a, c) {
      const p = P[next]; next = (next + 1) % max;
      p.life = 0; p.max = 1.6 + Math.random() * 1.4; p.x = x; p.y = y + 0.3; p.z = z;
      p.vx = vx * 0.3 + (Math.random() - 0.5) * 1.6; p.vz = vz * 0.3 + (Math.random() - 0.5) * 1.6; p.vy = 0.6 + Math.random() * 0.8;
      p.s0 = s * (0.8 + Math.random() * 0.4); p.grow = 2.4 + Math.random(); p.a0 = a; const cc = c || 0xdedede;
      p.r = ((cc >> 16) & 255) / 255; p.g = ((cc >> 8) & 255) / 255; p.b = (cc & 255) / 255;
    },
    update(dt, pxScale) {
      m.uniforms.uScale.value = pxScale;
      for (let i = 0; i < max; i++) {
        const p = P[i];
        if (p.life >= p.max) { alpha[i] = 0; continue; }
        p.life += dt; const k = p.life / p.max;
        p.x += p.vx * dt; p.y += p.vy * dt; p.z += p.vz * dt; p.vx *= 0.97; p.vz *= 0.97; p.vy *= 0.985;
        pos[i * 3] = p.x; pos[i * 3 + 1] = p.y; pos[i * 3 + 2] = p.z;
        size[i] = p.s0 * (1 + k * p.grow); alpha[i] = p.a0 * Math.min(1, p.life * 8) * (1 - k) * (1 - k);
        col[i * 3] = p.r; col[i * 3 + 1] = p.g; col[i * 3 + 2] = p.b;
      }
      for (const n of ['position', 'aSize', 'aAlpha', 'aColor']) g.attributes[n].needsUpdate = true;
    },
    dispose() { scene.remove(pts); g.dispose(); m.dispose(); tex.dispose(); }
  };
}

// ---------- skid marks: ring buffer of quads ----------
export function makeSkids(scene, maxQuads) {
  const pos = new Float32Array(maxQuads * 4 * 3), col = new Float32Array(maxQuads * 4 * 4), idx = new Uint32Array(maxQuads * 6);
  for (let i = 0; i < maxQuads; i++) { const a = i * 4; idx.set([a, a + 1, a + 2, a + 1, a + 3, a + 2], i * 6); }
  const g = new THREE.BufferGeometry();
  const pa = new THREE.BufferAttribute(pos, 3).setUsage(THREE.DynamicDrawUsage), ca = new THREE.BufferAttribute(col, 4).setUsage(THREE.DynamicDrawUsage);
  g.setAttribute('position', pa); g.setAttribute('color', ca); g.setIndex(new THREE.BufferAttribute(idx, 1));
  const m = new THREE.MeshBasicMaterial({ color: 0x0a0a0a, vertexColors: true, transparent: true, depthWrite: false, polygonOffset: true, polygonOffsetFactor: -4, polygonOffsetUnits: -4 });
  const mesh = new THREE.Mesh(g, m); mesh.frustumCulled = false; mesh.renderOrder = 1; scene.add(mesh);
  let next = 0; const last = new Map();
  const dirty = [];
  return {
    mesh,
    // key: one per tyre; call each frame with the tyre contact point while it slides; call end(key) when it stops
    add(key, x, y, z, rx, rz, w, a) {
      const prev = last.get(key);
      if (prev && (x - prev.x) ** 2 + (z - prev.z) ** 2 < 0.25) return;
      if (prev) {
        const i = next; next = (next + 1) % maxQuads;
        const v = [prev.x - prev.rx * w, prev.y, prev.z - prev.rz * w, prev.x + prev.rx * w, prev.y, prev.z + prev.rz * w, x - rx * w, y, z - rz * w, x + rx * w, y, z + rz * w];
        pos.set(v, i * 12);
        for (let k = 0; k < 4; k++) col.set([1, 1, 1, k < 2 ? prev.a : a], i * 16 + k * 4);
        dirty.push(i);
      }
      last.set(key, { x, y, z, rx, rz, a });
    },
    end(key) { last.delete(key); },
    clear() { pos.fill(0); col.fill(0); pa.needsUpdate = ca.needsUpdate = true; last.clear(); },
    flush() {
      if (!dirty.length) return;
      pa.clearUpdateRanges(); ca.clearUpdateRanges();
      dirty.sort((a, b) => a - b);
      let s = dirty[0], e = dirty[0];
      const push = () => { pa.addUpdateRange(s * 12, (e - s + 1) * 12); ca.addUpdateRange(s * 16, (e - s + 1) * 16); };
      for (let k = 1; k < dirty.length; k++) { if (dirty[k] === e + 1) e = dirty[k]; else { push(); s = e = dirty[k]; } }
      push(); dirty.length = 0;
      pa.needsUpdate = ca.needsUpdate = true;
    },
    dispose() { scene.remove(mesh); g.dispose(); m.dispose(); }
  };
}

// ---------- post-processing ----------
const FXShader = {
  uniforms: { tDiffuse: { value: null }, uBlur: { value: 0 }, uCenter: { value: new THREE.Vector2(0.5, 0.52) }, uVig: { value: 0.32 }, uSat: { value: 1.06 }, uContrast: { value: 1.04 }, uTint: { value: new THREE.Vector3(1.0, 0.99, 0.97) }, uTime: { value: 0 }, uGrain: { value: 0.012 } },
  vertexShader: 'varying vec2 vUv; void main(){ vUv = uv; gl_Position = projectionMatrix * modelViewMatrix * vec4(position, 1.0); }',
  fragmentShader: `uniform sampler2D tDiffuse; uniform float uBlur; uniform vec2 uCenter; uniform float uVig; uniform float uSat; uniform float uContrast; uniform vec3 uTint; uniform float uTime; uniform float uGrain; varying vec2 vUv;
    float h(vec2 p){ return fract(sin(dot(p, vec2(12.9898,78.233)) + uTime) * 43758.5453); }
    void main(){
      vec2 d = vUv - uCenter; float r = length(d);
      vec4 c = texture2D(tDiffuse, vUv);
      if (uBlur > 0.001) {
        float k = uBlur * smoothstep(0.12, 0.75, r);
        vec4 acc = c; float wsum = 1.0;
        for (int i = 1; i <= SAMPLES; i++) { float t = float(i) / float(SAMPLES); float w = 1.0 - t * 0.5; acc += texture2D(tDiffuse, vUv - d * k * t * 0.16) * w; wsum += w; }
        c = acc / wsum;
      }
      vec3 col = c.rgb;
      float l = dot(col, vec3(0.2126, 0.7152, 0.0722));
      col = mix(vec3(l), col, uSat);
      col = (col - 0.5) * uContrast + 0.5;
      col *= uTint;
      col *= 1.0 - uVig * smoothstep(0.35, 0.95, r * 1.25);
      col += (h(vUv * 913.0) - 0.5) * uGrain;
      gl_FragColor = vec4(max(col, 0.0), c.a);
    }`
};

export function makeComposer(renderer, scene, camera, q, w, h, hideForAO) {
  const rt = new THREE.WebGLRenderTarget(w, h, { type: THREE.HalfFloatType, samples: q.msaa || 0 });
  const composer = new EffectComposer(renderer, rt);
  composer.setPixelRatio(renderer.getPixelRatio());
  composer.setSize(w, h);
  composer.addPass(new RenderPass(scene, camera));
  let ao = null;
  if (q.ao) {
    ao = new GTAOPass(scene, camera, w, h);
    ao.output = GTAOPass.OUTPUT.Default;
    ao.blendIntensity = 0.85;
    ao.updateGtaoMaterial({ radius: 0.6, distanceExponent: 1.5, thickness: 1.2, scale: 1.0, samples: q.ao });
    ao.updatePdMaterial({ lumaPhi: 10, depthPhi: 2, normalPhi: 3, radius: 6, rings: 2, samples: 12 });
    // grass cards make noisy AO, so leave them out of the AO normal/depth pass
    const orig = ao.render.bind(ao);
    ao.render = (...a) => { const vis = hideForAO.map(o => o.visible); hideForAO.forEach(o => o.visible = false); const r = orig(...a); hideForAO.forEach((o, i) => o.visible = vis[i]); return r; };
    composer.addPass(ao);
  }
  let bloom = null;
  if (q.bloom) { bloom = new UnrealBloomPass(new THREE.Vector2(w, h), 0.32, 0.45, 0.92); composer.addPass(bloom); }
  const fx = new ShaderPass(Object.assign({}, FXShader, { defines: { SAMPLES: q.blurSamples || 8 }, uniforms: THREE.UniformsUtils.clone(FXShader.uniforms) }));
  composer.addPass(fx);
  composer.addPass(new OutputPass());
  if (!q.msaa && q.smaa) composer.addPass(new SMAAPass(w * renderer.getPixelRatio(), h * renderer.getPixelRatio()));
  return {
    composer, fx, bloom, ao,
    setSize(w2, h2) { composer.setPixelRatio(renderer.getPixelRatio()); composer.setSize(w2, h2); },
    render(dt) { fx.uniforms.uTime.value = (fx.uniforms.uTime.value + dt) % 100; composer.render(dt); },
    dispose() { composer.passes.forEach(p => p.dispose && p.dispose()); rt.dispose(); composer.dispose && composer.dispose(); }
  };
}
