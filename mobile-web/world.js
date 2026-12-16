// Apex Coast: the world (terrain, road, sea, sky, clouds, buildings, trees, grass, rocks).
import * as THREE from 'three';
import { Sky } from 'three/addons/objects/Sky.js';
import { Water } from 'three/addons/objects/Water.js';
import { mergeGeometries } from 'three/addons/utils/BufferGeometryUtils.js';
import * as TX from './textures.js';

export function buildWorld(ctx) {
  const { S, q, height, nearestTrack, sunDir } = ctx;
  const T = S.track, RH = S.ROAD_HALF, WALL = S.WALL, { clamp, lerp, smooth } = S;
  const group = new THREE.Group(); group.name = 'world';
  const disposables = [];
  const keep = o => { disposables.push(o); return o; };
  const timeUniform = { value: 0 };
  const rnd = S.rng(9);
  const inCity = (x, z) => x < -330 && z > -420 && z < 300;
  const free = (x, z, minD) => { const n = nearestTrack(x, z); return !n || n.d > minD; };
  const aniso = q.aniso;

  // ---------- textures ----------
  const R = q.texRes;
  const tex = {
    road: TX.roadTextures(Math.min(R, 512), aniso), grass: TX.grassTexture(R, aniso), sand: TX.sandTexture(R, aniso),
    rock: TX.rockTexture(R, aniso), dirt: TX.dirtTexture(R, aniso), macro: TX.macroTexture(),
    facade: TX.facadeTextures(), kerb: TX.kerbTexture(), checker: TX.checkerTexture(), banner: TX.bannerTexture()
  };
  for (const v of Object.values(tex)) { if (v.isTexture) keep(v); else for (const t of Object.values(v)) if (t && t.isTexture) keep(t); }

  // ---------- sky, sun light, environment, fog ----------
  const sky = new Sky(); sky.scale.setScalar(8000); sky.frustumCulled = false;
  const su = sky.material.uniforms;
  su.turbidity.value = 4.5; su.rayleigh.value = 1.3; su.mieCoefficient.value = 0.004; su.mieDirectionalG.value = 0.82;
  su.sunPosition.value.copy(sunDir);
  // add a brightness scale so the sky can be matched to the lighting
  sky.material.uniforms.skyScale = { value: 1 };
  sky.material.fragmentShader = sky.material.fragmentShader.replace('uniform vec3 up;', 'uniform vec3 up;\nuniform float skyScale;').replace('gl_FragColor = vec4( retColor, 1.0 );', 'gl_FragColor = vec4( retColor * skyScale, 1.0 );');
  group.add(sky); keep(sky.geometry); keep(sky.material);

  // measure the sky at the horizon, then set its scale, the fog colour and the environment map
  const envScene = new THREE.Scene(); const envSky = new Sky(); envSky.material = sky.material; envSky.scale.setScalar(100); envScene.add(envSky);
  let horizon = new THREE.Color(0.55, 0.68, 0.82), measured = 0;
  try {
    const crt = new THREE.WebGLCubeRenderTarget(16, { type: THREE.FloatType });
    const cc = new THREE.CubeCamera(0.1, 1000, crt);
    cc.update(ctx.renderer, envScene);
    const buf = new Float32Array(16 * 4), acc = [0, 0, 0]; let n = 0;
    for (const face of [0, 1, 4, 5]) for (const row of [9, 10]) {
      buf.fill(0); ctx.renderer.readRenderTargetPixels(crt, 0, row, 16, 1, buf, face);
      for (let i = 0; i < 16; i++) { acc[0] += buf[i * 4]; acc[1] += buf[i * 4 + 1]; acc[2] += buf[i * 4 + 2]; n++; }
    }
    crt.dispose();
    measured = (acc[0] + acc[1] + acc[2]) / (3 * n);
    if (measured > 0.01 && isFinite(measured)) horizon.setRGB(acc[0] / n, acc[1] / n, acc[2] / n);
  } catch (e) { measured = 0; }
  const skyScale = measured > 0.01 && isFinite(measured) ? 0.95 / measured : 0.45;
  sky.material.uniforms.skyScale.value = skyScale;
  if (measured > 0.01 && isFinite(measured)) horizon.multiplyScalar(skyScale);
  const pmrem = new THREE.PMREMGenerator(ctx.renderer);
  const envRT = pmrem.fromScene(envScene, 0, 0.1, 1000); pmrem.dispose(); keep(envRT);
  ctx.scene.environment = envRT.texture;
  ctx.scene.environmentIntensity = 1.0;
  ctx.scene.background = null;
  ctx.scene.fog = new THREE.FogExp2(horizon.clone(), q.fogDensity);
  ctx.horizon = horizon;

  const sun = new THREE.DirectionalLight(0xfff0dc, 5.2);
  sun.position.copy(sunDir).multiplyScalar(300);
  group.add(sun); group.add(sun.target);
  if (q.shadow) {
    sun.castShadow = true;
    sun.shadow.mapSize.set(q.shadow, q.shadow);
    const r = q.shadowRange; Object.assign(sun.shadow.camera, { left: -r, right: r, top: r, bottom: -r, near: 1, far: 900 });
    sun.shadow.bias = -0.0002; sun.shadow.normalBias = 0.035; sun.shadow.radius = 2;
    sun.shadow.camera.updateProjectionMatrix();
  }
  const hemi = new THREE.HemisphereLight(0xcfe3ff, 0x4d5a38, 0.25); group.add(hemi);

  // ---------- clouds ----------
  const cloudMat = keep(new THREE.ShaderMaterial({
    transparent: true, depthWrite: false, fog: false, side: THREE.DoubleSide,
    defines: { OCT: q.cloudOct },
    uniforms: { uTime: timeUniform, uLit: { value: horizon.clone().multiplyScalar(1.45) }, uShade: { value: horizon.clone().multiplyScalar(0.72) }, uSun: { value: sunDir.clone() }, uCover: { value: 0.56 } },
    vertexShader: 'varying vec3 vW; void main(){ vec4 w = modelMatrix*vec4(position,1.0); vW = w.xyz; gl_Position = projectionMatrix*viewMatrix*w; }',
    fragmentShader: `uniform float uTime; uniform vec3 uLit; uniform vec3 uShade; uniform vec3 uSun; uniform float uCover; varying vec3 vW;
      float hash(vec2 p){ return fract(sin(dot(p, vec2(127.1,311.7)))*43758.5453); }
      float noise(vec2 p){ vec2 i=floor(p), f=fract(p); vec2 u=f*f*(3.0-2.0*f); return mix(mix(hash(i),hash(i+vec2(1,0)),u.x), mix(hash(i+vec2(0,1)),hash(i+vec2(1,1)),u.x), u.y); }
      float fbm(vec2 p){ float s=0.0, a=0.5; for(int i=0;i<OCT;i++){ s+=a*noise(p); p=p*2.03+vec2(1.7,9.2); a*=0.5; } return s; }
      void main(){
        vec2 p = vW.xz*0.00032 + vec2(uTime*0.0035, uTime*0.0012);
        float n = fbm(p);
        float c = smoothstep(uCover, uCover+0.22, n);
        float n2 = fbm(p + normalize(uSun.xz)*0.035);
        vec3 col = mix(uShade, uLit, clamp(0.55 + (n - n2)*7.0, 0.0, 1.0));
        float d = length(vW - cameraPosition);
        float fade = smoothstep(9000.0, 3500.0, d);
        gl_FragColor = vec4(col, c*fade*0.92);
      }`
  }));
  const clouds = new THREE.Mesh(keep(new THREE.PlaneGeometry(26000, 26000)), cloudMat);
  clouds.rotation.x = -Math.PI / 2; clouds.position.y = 1500; clouds.renderOrder = -1; clouds.frustumCulled = false;
  group.add(clouds);

  // ---------- terrain ----------
  const X0 = -1300, X1 = 1000, Z0 = -1400, Z1 = 1300;
  const terrainMat = keep(new THREE.MeshStandardMaterial({ color: 0xffffff, roughness: 1, metalness: 0, normalMap: tex.grass.normalMap, normalScale: new THREE.Vector2(0.9, 0.9) }));
  terrainMat.onBeforeCompile = sh => {
    Object.assign(sh.uniforms, { tGrass: { value: tex.grass.map }, tSand: { value: tex.sand.map }, tRock: { value: tex.rock.map }, tDirt: { value: tex.dirt.map }, tMacro: { value: tex.macro },
      tSandN: { value: tex.sand.normalMap }, tRockN: { value: tex.rock.normalMap }, tDirtN: { value: tex.dirt.normalMap } });
    sh.vertexShader = 'attribute vec4 splat;\nvarying vec4 vSplat;\nvarying vec3 vWPos;\n' + sh.vertexShader.replace('#include <begin_vertex>', '#include <begin_vertex>\nvSplat = splat; vWPos = (modelMatrix * vec4(position, 1.0)).xyz;');
    sh.fragmentShader = 'uniform sampler2D tGrass, tSand, tRock, tDirt, tMacro, tSandN, tRockN, tDirtN;\nvarying vec4 vSplat;\nvarying vec3 vWPos;\n' + sh.fragmentShader
      .replace('#include <map_fragment>', `
        vec2 tuv = vWPos.xz;
        float macro = texture2D(tMacro, tuv * 0.0021).r;
        float macro2 = texture2D(tMacro, tuv * 0.013 + 0.37).r;
        vec4 w = vSplat / max(dot(vSplat, vec4(1.0)), 0.001);
        vec3 cg = mix(texture2D(tGrass, tuv * 0.16).rgb, texture2D(tGrass, tuv * 0.031).rgb, 0.45) * mix(0.72, 1.18, macro) * mix(0.9, 1.08, macro2);
        vec3 cs = mix(texture2D(tSand, tuv * 0.21).rgb, texture2D(tSand, tuv * 0.043).rgb, 0.4);
        vec3 cr = mix(texture2D(tRock, tuv * 0.085).rgb, texture2D(tRock, tuv * 0.021).rgb, 0.4) * mix(0.8, 1.1, macro2);
        vec3 cd = texture2D(tDirt, tuv * 0.18).rgb * mix(0.85, 1.05, macro);
        float wet = smoothstep(1.0, 0.3, vWPos.y);
        cs *= mix(1.0, 0.62, wet);
        diffuseColor.rgb *= cg * w.x + cs * w.y + cr * w.z + cd * w.w;
        float terrRough = 0.96 * w.x + mix(0.9, 0.35, wet) * w.y + 0.82 * w.z + 0.93 * w.w;`)
      .replace('#include <roughnessmap_fragment>', '#include <roughnessmap_fragment>\nroughnessFactor = terrRough;')
      .replace('#include <normal_fragment_maps>', `
        #ifdef USE_NORMALMAP_TANGENTSPACE
          vec3 nG = texture2D(normalMap, vNormalMapUv).xyz * 2.0 - 1.0;
          vec3 nS = texture2D(tSandN, tuv * 0.21).xyz * 2.0 - 1.0;
          vec3 nR = texture2D(tRockN, tuv * 0.085).xyz * 2.0 - 1.0;
          vec3 nD = texture2D(tDirtN, tuv * 0.18).xyz * 2.0 - 1.0;
          vec3 mapN = normalize(nG * w.x + nS * w.y + nR * w.z * 1.4 + nD * w.w);
          mapN.xy *= normalScale;
          normal = normalize(tbn * mapN);
        #endif`);
  };

  function terrainGeometry(x0, x1, z0, z1, step, hfn, skip) {
    const nx = Math.round((x1 - x0) / step) + 1, nz = Math.round((z1 - z0) / step) + 1;
    const P = new Float32Array(nx * nz * 3), UV = new Float32Array(nx * nz * 2);
    for (let iz = 0; iz < nz; iz++) for (let ix = 0; ix < nx; ix++) {
      const x = x0 + ix * step, z = z0 + iz * step, k = iz * nx + ix;
      P[k * 3] = x; P[k * 3 + 1] = hfn(x, z); P[k * 3 + 2] = z; UV[k * 2] = x * 0.16; UV[k * 2 + 1] = z * 0.16;
    }
    const idx = [];
    for (let iz = 0; iz < nz - 1; iz++) for (let ix = 0; ix < nx - 1; ix++) {
      if (skip && skip(x0 + ix * step, z0 + iz * step, step)) continue;
      const a = iz * nx + ix, b = a + 1, d = a + nx, e = d + 1;
      idx.push(a, d, b, b, d, e);
    }
    const g = new THREE.BufferGeometry();
    g.setAttribute('position', new THREE.BufferAttribute(P, 3));
    g.setAttribute('uv', new THREE.BufferAttribute(UV, 2));
    g.setIndex(nx * nz > 65535 ? new THREE.Uint32BufferAttribute(idx, 1) : new THREE.Uint16BufferAttribute(idx, 1));
    g.computeVertexNormals();
    // splat weights: grass, sand, rock, dirt
    const N = g.attributes.normal, SP = new Float32Array(nx * nz * 4);
    for (let k = 0; k < nx * nz; k++) {
      const x = P[k * 3], y = P[k * 3 + 1], z = P[k * 3 + 2], ny = N.getY(k);
      const n = nearestTrack(x, z), coast = S.coastX(z);
      let grass = 1, sand = 0, rock = 0, dirt = 0;
      const beach = clamp(1 - (y - 0.8) / 1.6, 0, 1) * clamp((x - (coast - 70)) / 30, 0, 1);
      sand = Math.max(beach, y < 0.4 ? 1 : 0);
      rock = clamp((0.86 - ny) * 7, 0, 1) + clamp((y - 38) / 25, 0, 0.85);
      if (Math.hypot(x - 560, z - 120) < 260 && y > 2) rock = Math.max(rock, clamp((y - 6) / 30, 0.2, 0.9));
      if (n && n.d < RH + 5) dirt = clamp(1 - (n.d - RH - 1.5) / 3.5, 0, 1) * 0.9;
      grass = Math.max(0, 1 - sand - rock - dirt);
      const s = grass + sand + rock + dirt || 1;
      SP[k * 4] = grass / s; SP[k * 4 + 1] = sand / s; SP[k * 4 + 2] = Math.min(1, rock) / s; SP[k * 4 + 3] = dirt / s;
    }
    g.setAttribute('splat', new THREE.BufferAttribute(SP, 4));
    return keep(g);
  }
  const terrain = new THREE.Mesh(terrainGeometry(X0, X1, Z0, Z1, q.terrainStep, height), terrainMat);
  terrain.receiveShadow = !!q.shadow; group.add(terrain);
  // far land with mountains to the west, north and south; the sea lies east
  const mtn = TX.makeFbm(5, 4, 404);
  const outside = (x, z) => Math.max(X0 - x, x - X1, Z0 - z, z - Z1, 0);
  const farH = (x, z) => {
    const o = outside(x, z); let h = height(x, z) - 0.4;
    const land = clamp((S.coastX(z) - 150 - x) / 400, 0, 1);
    if (o > 0 && land > 0) {
      const n = mtn(((x + 9000) / 9000) % 1, ((z + 9000) / 9000) % 1), ridge = 1 - Math.abs(n * 2 - 1);
      h += smooth(0, 1400, o) * land * (60 + ridge * ridge * 620 + n * 120);
    }
    return h;
  };
  const far = new THREE.Mesh(terrainGeometry(-5000, 3000, -5000, 5000, q.farStep, farH, (x, z, st) => x >= X0 && x + st <= X1 && z >= Z0 && z + st <= Z1), terrainMat);
  far.receiveShadow = false; group.add(far);

  // ---------- sea ----------
  const waterNormals = keep(TX.waterNormals(q.waterTex));
  let water;
  if (q.waterReflect) {
    water = new Water(keep(new THREE.PlaneGeometry(30000, 30000)), {
      textureWidth: q.waterReflect, textureHeight: q.waterReflect, waterNormals, sunDirection: sunDir.clone(), sunColor: 0xfff1d8,
      waterColor: 0x0a4256, distortionScale: 2.2, fog: true, alpha: 1
    });
    water.material.uniforms.size.value = 2.2;
    keep(water.material);
  } else {
    waterNormals.repeat.set(1800, 1800);
    water = new THREE.Mesh(keep(new THREE.PlaneGeometry(30000, 30000)), keep(new THREE.MeshStandardMaterial({ color: 0x0b4d62, roughness: 0.06, metalness: 0.0, normalMap: waterNormals, normalScale: new THREE.Vector2(0.35, 0.35), envMapIntensity: 1.2 })));
  }
  water.rotation.x = -Math.PI / 2; water.position.y = 0.25; group.add(water);

  // ---------- road ----------
  const N = T.N;
  {
    const rp = [], ru = [], ri = [];
    for (let i = 0; i <= N; i++) {
      const j = i % N, x = T.x[j], z = T.z[j], y = T.y[j] + 0.07, rx = -T.tz[j], rz = T.tx[j];
      rp.push(x - rx * RH, y, z - rz * RH, x + rx * RH, y, z + rz * RH);
      const v = i * T.step / 28; ru.push(0, v, 1, v);
      if (i < N) { const a = i * 2; ri.push(a, a + 1, a + 2, a + 1, a + 3, a + 2); }
    }
    const rg = new THREE.BufferGeometry();
    rg.setAttribute('position', new THREE.Float32BufferAttribute(rp, 3)); rg.setAttribute('uv', new THREE.Float32BufferAttribute(ru, 2));
    rg.setIndex(ri); rg.computeVertexNormals(); keep(rg);
    const rm = keep(new THREE.MeshStandardMaterial({ map: tex.road.map, normalMap: tex.road.normalMap, roughnessMap: tex.road.roughnessMap, normalScale: new THREE.Vector2(0.7, 0.7), roughness: 1, metalness: 0, polygonOffset: true, polygonOffsetFactor: -2, polygonOffsetUnits: -2 }));
    const road = new THREE.Mesh(rg, rm); road.receiveShadow = !!q.shadow; group.add(road);
  }
  // kerbs on bends
  {
    const kp = [], ku = [], ki = [];
    for (const side of [-1, 1]) {
      let run = false;
      for (let i = 0; i <= N; i++) {
        const j = i % N, on = Math.abs(T.curv[j]) > 1 / 110;
        if (!on) { run = false; continue; }
        const x = T.x[j], z = T.z[j], y = T.y[j] + 0.1, rx = -T.tz[j], rz = T.tx[j];
        const a0 = side * RH, a1 = side * (RH + 1.3), v = i * T.step / 4;
        if (run) { const a = kp.length / 3 - 2; ki.push(a, a + 1, a + 2, a + 1, a + 3, a + 2); }
        run = true;
        kp.push(x + rx * a0, y, z + rz * a0, x + rx * a1, y + 0.06, z + rz * a1); ku.push(0, v, 1, v);
      }
    }
    const kg = keep(new THREE.BufferGeometry());
    kg.setAttribute('position', new THREE.Float32BufferAttribute(kp, 3)); kg.setAttribute('uv', new THREE.Float32BufferAttribute(ku, 2));
    kg.setIndex(ki); kg.computeVertexNormals();
    const km = new THREE.Mesh(kg, keep(new THREE.MeshStandardMaterial({ map: tex.kerb, roughness: 0.55, side: THREE.DoubleSide, polygonOffset: true, polygonOffsetFactor: -3, polygonOffsetUnits: -3 })));
    km.receiveShadow = !!q.shadow; group.add(km);
  }
  // guard rails: a W-shaped steel beam on posts
  {
    const gp = [], gn = [], gc = [], gi = [];
    const steel = new THREE.Color(0xd3d8dd), red = new THREE.Color(0xc8323a);
    const prof = [[0.42, 0.0], [0.52, 0.07], [0.62, 0.0], [0.72, 0.07], [0.82, 0.0]];
    for (const side of [-1, 1]) {
      const start = gp.length / 3;
      for (let i = 0; i <= N; i++) {
        const j = i % N, rx = -T.tz[j], rz = T.tx[j], d = side * (WALL + 1.1), y = T.y[j];
        const cc = (Math.abs(T.curv[j]) > 1 / 110 && (i >> 2) % 2) ? red : steel;
        for (const [py, off] of prof) {
          const o = d - side * off;
          gp.push(T.x[j] + rx * o, y + py, T.z[j] + rz * o); gn.push(-rx * side, 0.15, -rz * side); gc.push(cc.r, cc.g, cc.b);
        }
        if (i < N) for (let k = 0; k < prof.length - 1; k++) { const a = start + i * prof.length + k, b = a + prof.length; gi.push(a, a + 1, b, a + 1, b + 1, b); }
      }
    }
    const gg = keep(new THREE.BufferGeometry());
    gg.setAttribute('position', new THREE.Float32BufferAttribute(gp, 3)); gg.setAttribute('normal', new THREE.Float32BufferAttribute(gn, 3)); gg.setAttribute('color', new THREE.Float32BufferAttribute(gc, 3));
    gg.setIndex(gi);
    const rail = new THREE.Mesh(gg, keep(new THREE.MeshStandardMaterial({ vertexColors: true, metalness: 0.75, roughness: 0.32, side: THREE.DoubleSide })));
    rail.castShadow = rail.receiveShadow = !!q.shadow; group.add(rail);
    const postG = keep(new THREE.BoxGeometry(0.12, 0.95, 0.16)); postG.translate(0, 0.475, 0);
    const posts = new THREE.InstancedMesh(postG, keep(new THREE.MeshStandardMaterial({ color: 0x8b939a, metalness: 0.6, roughness: 0.5 })), Math.ceil(N / 2) * 2);
    const m4 = new THREE.Matrix4(); let pc = 0;
    for (const side of [-1, 1]) for (let i = 0; i < N; i += 2) {
      const rx = -T.tz[i], rz = T.tx[i], d = side * (WALL + 1.25);
      m4.makeRotationY(Math.atan2(T.tx[i], T.tz[i])).setPosition(T.x[i] + rx * d, T.y[i], T.z[i] + rz * d); posts.setMatrixAt(pc++, m4);
    }
    posts.count = pc; posts.castShadow = !!q.shadow; posts.computeBoundingSphere(); group.add(posts);
  }

  // ---------- start line, gantry, grandstand ----------
  const s0 = S.pointAt(0, 0);
  {
    const line = new THREE.Mesh(keep(new THREE.PlaneGeometry(RH * 2, 2)), keep(new THREE.MeshStandardMaterial({ map: tex.checker, roughness: 0.7, polygonOffset: true, polygonOffsetFactor: -4, polygonOffsetUnits: -4 })));
    line.rotation.set(-Math.PI / 2, 0, s0.head); line.position.set(s0.x, s0.y + 0.08, s0.z); line.receiveShadow = !!q.shadow; group.add(line);
    const gantry = new THREE.Group();
    const steelM = keep(new THREE.MeshStandardMaterial({ color: 0x2a3a40, metalness: 0.7, roughness: 0.4 }));
    for (const sd of [-1, 1]) { const p = new THREE.Mesh(keep(new THREE.BoxGeometry(0.6, 7.5, 0.6)), steelM); p.position.set(sd * (RH + 2.2), 3.75, 0); p.castShadow = true; gantry.add(p); }
    const bm = keep(new THREE.MeshStandardMaterial({ map: tex.banner, roughness: 0.5, emissive: 0xffffff, emissiveMap: tex.banner, emissiveIntensity: 0.15 }));
    const ban = new THREE.Mesh(keep(new THREE.BoxGeometry(RH * 2 + 5, 1.6, 0.4)), [steelM, steelM, steelM, steelM, bm, bm]);
    ban.position.y = 7; ban.castShadow = true; gantry.add(ban);
    gantry.position.set(s0.x, s0.y, s0.z); gantry.rotation.y = s0.head; group.add(gantry);
    // grandstand on the higher side of the start straight
    const side = S.rawHeight(S.pointAt(0, 40).x, S.pointAt(0, 40).z) > S.rawHeight(S.pointAt(0, -40).x, S.pointAt(0, -40).z) ? 1 : -1;
    const stand = new THREE.Group(), concrete = keep(new THREE.MeshStandardMaterial({ color: 0xbfc3c6, roughness: 0.85 }));
    const seatCols = [0x1f5fd1, 0xe0303a, 0xf2c014].map(c => keep(new THREE.MeshStandardMaterial({ color: c, roughness: 0.6 })));
    for (let r = 0; r < 8; r++) {
      const step = new THREE.Mesh(keep(new THREE.BoxGeometry(60, 0.6 + r * 0.6, 1.4)), concrete); step.position.set(0, (0.6 + r * 0.6) / 2, r * 1.4); step.castShadow = step.receiveShadow = true; stand.add(step);
      const seats = new THREE.Mesh(keep(new THREE.BoxGeometry(58, 0.35, 0.5)), seatCols[r % 3]); seats.position.set(0, 0.6 + r * 0.6 + 0.17, r * 1.4 - 0.3); stand.add(seats);
    }
    const roof = new THREE.Mesh(keep(new THREE.BoxGeometry(62, 0.3, 13)), keep(new THREE.MeshStandardMaterial({ color: 0xe9ecef, metalness: 0.4, roughness: 0.35 })));
    roof.position.set(0, 9.5, 5); roof.castShadow = true; stand.add(roof);
    for (const x of [-29, 0, 29]) { const c = new THREE.Mesh(keep(new THREE.BoxGeometry(0.5, 9.5, 0.5)), steelM); c.position.set(x, 4.75, 11); stand.add(c); }
    // spectators
    if (q.crowd) {
      const body = keep(new THREE.CapsuleGeometry(0.22, 0.6, 2, 6)); body.translate(0, 0.55, 0);
      const crowd = new THREE.InstancedMesh(body, keep(new THREE.MeshStandardMaterial({ roughness: 0.8 })), 8 * 70);
      const m = new THREE.Matrix4(), c = new THREE.Color(); let k = 0;
      for (let r = 0; r < 8; r++) for (let i = 0; i < 70; i++) {
        if (rnd() < 0.3) continue;
        m.makeTranslation(-28 + i * 0.8 + rnd() * 0.3, 0.6 + r * 0.6 + 0.2, r * 1.4 - 0.1); crowd.setMatrixAt(k, m);
        c.setHSL(rnd(), 0.5 + rnd() * 0.4, 0.3 + rnd() * 0.4); crowd.setColorAt(k++, c);
      }
      crowd.count = k; crowd.computeBoundingSphere(); stand.add(crowd);
    }
    const sp = S.pointAt(18, side * (WALL + 8));
    stand.position.set(sp.x, height(sp.x, sp.z) - 0.3, sp.z); stand.rotation.y = s0.head + (side > 0 ? -Math.PI / 2 : Math.PI / 2);
    group.add(stand);
  }

  // ---------- buildings ----------
  function boxBuilder() {
    const p = [], n = [], uv = [], col = [], ix = [];
    function quad(a, b, c, d, nn, uw, vh, color) {
      const base = p.length / 3;
      for (const v of [a, b, c, d]) { p.push(v[0], v[1], v[2]); n.push(nn[0], nn[1], nn[2]); col.push(color.r, color.g, color.b); }
      uv.push(0, 0, uw, 0, uw, vh, 0, vh); ix.push(base, base + 1, base + 2, base, base + 2, base + 3);
    }
    return {
      box(cx, y0, cz, w, h, d, rot, color, roofColor, uScale, vScale) {
        const cs = Math.cos(rot), sn = Math.sin(rot);
        const P = (lx, ly, lz) => [cx + lx * cs + lz * sn, y0 + ly, cz - lx * sn + lz * cs];
        const Nn = (lx, lz) => [lx * cs + lz * sn, 0, -lx * sn + lz * cs];
        const hw = w / 2, hd = d / 2, uw = w / uScale, ud = d / uScale, vh = h / vScale;
        quad(P(-hw, 0, hd), P(hw, 0, hd), P(hw, h, hd), P(-hw, h, hd), Nn(0, 1), uw, vh, color);
        quad(P(hw, 0, -hd), P(-hw, 0, -hd), P(-hw, h, -hd), P(hw, h, -hd), Nn(0, -1), uw, vh, color);
        quad(P(hw, 0, hd), P(hw, 0, -hd), P(hw, h, -hd), P(hw, h, hd), Nn(1, 0), ud, vh, color);
        quad(P(-hw, 0, -hd), P(-hw, 0, hd), P(-hw, h, hd), P(-hw, h, -hd), Nn(-1, 0), ud, vh, color);
        quad(P(-hw, h, hd), P(hw, h, hd), P(hw, h, -hd), P(-hw, h, -hd), [0, 1, 0], 0.01, 0.01, roofColor);
      },
      roof(cx, y0, cz, w, d, rh, rot, color) {
        const cs = Math.cos(rot), sn = Math.sin(rot);
        const P = (lx, ly, lz) => [cx + lx * cs + lz * sn, y0 + ly, cz - lx * sn + lz * cs];
        const hw = w / 2 + 0.4, hd = d / 2 + 0.4;
        const n1 = [sn * 0.7, 0.7, cs * 0.7], n2 = [-sn * 0.7, 0.7, -cs * 0.7];
        quad(P(-hw, 0, hd), P(hw, 0, hd), P(hw, rh, 0), P(-hw, rh, 0), n1, 0.01, 0.01, color);
        quad(P(hw, 0, -hd), P(-hw, 0, -hd), P(-hw, rh, 0), P(hw, rh, 0), n2, 0.01, 0.01, color);
        const b = p.length / 3, e1 = [cs, 0, -sn];
        for (const v of [P(hw, 0, hd), P(hw, 0, -hd), P(hw, rh, 0), P(-hw, 0, -hd), P(-hw, 0, hd), P(-hw, rh, 0)]) { p.push(...v); n.push(...e1); col.push(color.r * 0.9, color.g * 0.9, color.b * 0.9); uv.push(0, 0); }
        ix.push(b, b + 1, b + 2, b + 3, b + 4, b + 5);
      },
      mesh(mat) {
        const g = keep(new THREE.BufferGeometry());
        g.setAttribute('position', new THREE.Float32BufferAttribute(p, 3)); g.setAttribute('normal', new THREE.Float32BufferAttribute(n, 3));
        g.setAttribute('uv', new THREE.Float32BufferAttribute(uv, 2)); g.setAttribute('color', new THREE.Float32BufferAttribute(col, 3));
        g.setIndex(ix);
        return new THREE.Mesh(g, mat);
      }
    };
  }
  {
    const city = boxBuilder(), taken = [];
    const tints = [0xffffff, 0xe9dccb, 0xd5e3ee, 0xf1e2d2, 0xcfd8d4, 0xe8c9b8].map(c => new THREE.Color(c));
    const roofC = new THREE.Color(0x5c6268);
    for (let tries = 0; tries < 3000 && taken.length < q.buildings; tries++) {
      const x = -360 - rnd() * 440, z = -440 + rnd() * 740, w = 14 + rnd() * 16, d = 14 + rnd() * 16;
      if (!free(x, z, RH + 12 + Math.max(w, d) * 0.72)) continue;
      if (taken.some(b => Math.abs(b[0] - x) < (b[2] + w) / 2 + 4 && Math.abs(b[1] - z) < (b[3] + d) / 2 + 4)) continue;
      const farK = clamp((-x - 380) / 300, 0, 1), h = 10 + rnd() * 18 + farK * rnd() * 70, y = height(x, z) - 1;
      taken.push([x, z, w, d]);
      city.box(x, y, z, w, h + 1, d, 0, tints[(rnd() * tints.length) | 0], roofC, 8, 8);
    }
    const cm = city.mesh(keep(new THREE.MeshStandardMaterial({ map: tex.facade.map, roughnessMap: tex.facade.roughMetal, metalnessMap: tex.facade.roughMetal, vertexColors: true, roughness: 1, metalness: 1 })));
    cm.castShadow = cm.receiveShadow = !!q.shadow; group.add(cm);
    // tower
    const tower = new THREE.Group(), tm = keep(new THREE.MeshStandardMaterial({ color: 0xe3e6e9, roughness: 0.5 })), gm = keep(new THREE.MeshStandardMaterial({ color: 0x5d7f95, metalness: 0.9, roughness: 0.08 }));
    const parts = [[new THREE.CylinderGeometry(3.2, 5.5, 170, 16), tm, 85], [new THREE.CylinderGeometry(11, 9, 14, 24), tm, 160], [new THREE.CylinderGeometry(7, 11, 5, 24), gm, 169.5], [new THREE.CylinderGeometry(0.4, 1.8, 70, 8), tm, 207]];
    for (const [g, m, y] of parts) { keep(g); const o = new THREE.Mesh(g, m); o.position.y = y; o.castShadow = true; tower.add(o); }
    tower.position.set(-620, height(-620, -60), -60); group.add(tower);
    // houses
    const town = boxBuilder();
    const walls = [0xf6f3ea, 0xf2e6c9, 0xdde7ee, 0xf3d9d2, 0xe2ead6].map(c => new THREE.Color(c));
    const roofs = [0xb2453a, 0x5d6870, 0x8a4f3a, 0x37474f].map(c => new THREE.Color(c));
    for (let i = 0, made = 0; i < 2500 && made < q.houses; i++) {
      const x = -1100 + rnd() * 1050, z = -1200 + rnd() * 2350;
      if (inCity(x, z) || x > S.coastX(z) - 60 || !free(x, z, RH + 22)) continue;
      const y = height(x, z); if (y < 1) continue;
      const w = 8 + rnd() * 5, d = 6 + rnd() * 3, h = 3.2 + rnd() * 2.5, r = rnd() * Math.PI;
      town.box(x, y - 0.5, z, w, h + 0.5, d, r, walls[(rnd() * walls.length) | 0], walls[0], 100, 100);
      town.roof(x, y + h, z, w, d, 2.2, r, roofs[(rnd() * roofs.length) | 0]);
      made++;
    }
    const hm = town.mesh(keep(new THREE.MeshStandardMaterial({ vertexColors: true, roughness: 0.85 })));
    hm.castShadow = hm.receiveShadow = !!q.shadow; group.add(hm);
    // street lamps through the city
    const poleG = keep(mergeGeometries([new THREE.CylinderGeometry(0.09, 0.13, 8, 8).translate(0, 4, 0), new THREE.BoxGeometry(0.1, 0.1, 2.2).translate(0, 7.95, 1.0), new THREE.BoxGeometry(0.35, 0.12, 0.7).translate(0, 7.85, 2.0)]));
    const poles = new THREE.InstancedMesh(poleG, keep(new THREE.MeshStandardMaterial({ color: 0x3a4248, metalness: 0.6, roughness: 0.45 })), 200);
    const m = new THREE.Matrix4(); let k = 0;
    for (let s = 0; s < T.length && k < 200; s += 35) {
      const p = S.pointAt(s, 0); if (!inCity(p.x, p.z)) continue;
      for (const sd of [-1, 1]) { const pp = S.pointAt(s + (sd > 0 ? 0 : 17), sd * (WALL + 2.2)); m.makeRotationY(pp.head + (sd > 0 ? -Math.PI / 2 : Math.PI / 2)).setPosition(pp.x, height(pp.x, pp.z) - 0.2, pp.z); poles.setMatrixAt(k++, m); }
    }
    poles.count = k; poles.castShadow = !!q.shadow; poles.computeBoundingSphere(); group.add(poles);
  }

  // ---------- vegetation ----------
  const wind = (mat, amt) => {
    mat.onBeforeCompile = sh => {
      sh.uniforms.uTime = timeUniform;
      sh.vertexShader = 'uniform float uTime;\n' + sh.vertexShader.replace('#include <begin_vertex>', `#include <begin_vertex>
        #ifdef USE_INSTANCING
          vec3 ip = vec3(instanceMatrix[3][0], instanceMatrix[3][1], instanceMatrix[3][2]);
        #else
          vec3 ip = vec3(0.0);
        #endif
        float sway = sin(uTime * 1.5 + ip.x * 0.07 + ip.z * 0.05) * 0.6 + sin(uTime * 2.9 + ip.z * 0.13 + position.x) * 0.25;
        float hk = max(position.y - 1.0, 0.0);
        transformed.x += sway * ${amt.toFixed(3)} * hk; transformed.z += sway * ${(amt * 0.7).toFixed(3)} * hk;`);
    };
    return mat;
  };
  const leafMat = (map, extra) => keep(wind(new THREE.MeshStandardMaterial(Object.assign({ map, alphaTest: 0.45, side: THREE.DoubleSide, roughness: 0.78, metalness: 0, alphaToCoverage: !!q.msaa }, extra || {})), 0.035));
  const barkMat = keep(new THREE.MeshStandardMaterial({ color: 0x5b4634, roughness: 0.95, map: tex.dirt.map }));
  const leafTex = keep(TX.leafTexture(false, 3)), flowerTex = keep(TX.leafTexture(true, 4)), frondTex = keep(TX.frondTexture()), needleTex = keep(TX.needleTexture());

  // geometry helpers
  function cardCloud(count, cx, cy, cz, rx, ry, rz, size, seed) {
    const r = S.rng(seed), P = [], Nn = [], U = [], I = [];
    const c = new THREE.Vector3(cx, cy, cz), v = new THREE.Vector3(), q4 = new THREE.Quaternion(), e = new THREE.Euler();
    for (let i = 0; i < count; i++) {
      const th = r() * Math.PI * 2, ph = Math.acos(r() * 2 - 1), rad = 0.55 + r() * 0.45;
      const pc = new THREE.Vector3(cx + Math.sin(ph) * Math.cos(th) * rx * rad, cy + Math.cos(ph) * ry * rad, cz + Math.sin(ph) * Math.sin(th) * rz * rad);
      q4.setFromEuler(e.set(r() * 6.28, r() * 6.28, r() * 6.28));
      const s = size * (0.75 + r() * 0.5), b = P.length / 3;
      for (const [a, bb, u, w] of [[-1, -1, 0, 0], [1, -1, 1, 0], [1, 1, 1, 1], [-1, 1, 0, 1]]) {
        v.set(a * s / 2, bb * s / 2, 0).applyQuaternion(q4).add(pc); P.push(v.x, v.y, v.z);
        const nn = v.clone().sub(c).normalize(); Nn.push(nn.x, nn.y, nn.z); U.push(u, w);
      }
      I.push(b, b + 1, b + 2, b, b + 2, b + 3);
    }
    const g = new THREE.BufferGeometry();
    g.setAttribute('position', new THREE.Float32BufferAttribute(P, 3)); g.setAttribute('normal', new THREE.Float32BufferAttribute(Nn, 3)); g.setAttribute('uv', new THREE.Float32BufferAttribute(U, 2)); g.setIndex(I);
    return g;
  }
  function trunk(h, r0, r1, bend, segs) {
    const g = new THREE.CylinderGeometry(r1, r0, h, 7, segs, true); g.translate(0, h / 2, 0);
    if (bend) { const p = g.attributes.position; for (let i = 0; i < p.count; i++) { const t = p.getY(i) / h; p.setX(i, p.getX(i) + bend * t * t); } g.computeVertexNormals(); }
    return g;
  }
  function pineCards(h, seed) {
    const r = S.rng(seed), P = [], Nn = [], U = [], I = [];
    const tiers = 7;
    for (let L = 0; L < tiers; L++) {
      const y = h * (0.28 + L * 0.1), rad = (3.4 - L * 0.42), droop = 1.3;
      for (let k = 0; k < 7; k++) {
        const a = (k / 7) * Math.PI * 2 + r() * 0.5 + L, ca = Math.cos(a), sa = Math.sin(a), w = 1.6, b = P.length / 3;
        const px = -sa * w / 2, pz = ca * w / 2;
        const quad = [[px, y + 0.3, pz], [-px, y + 0.3, -pz], [ca * rad - px, y - droop, sa * rad - pz], [ca * rad + px, y - droop, sa * rad + pz]];
        for (const v of quad) P.push(v[0], v[1], v[2]);
        for (let t = 0; t < 4; t++) Nn.push(ca * 0.6, 0.8, sa * 0.6);
        U.push(0, 0, 1, 0, 1, 1, 0, 1);
        I.push(b, b + 1, b + 2, b, b + 2, b + 3);
      }
    }
    const tip = h * 0.95, b = P.length / 3; P.push(-0.8, h * 0.85, 0, 0.8, h * 0.85, 0, 0, tip + 1, 0); Nn.push(0, 1, 0, 0, 1, 0, 0, 1, 0); U.push(0, 0, 1, 0, 0.5, 1); I.push(b, b + 1, b + 2);
    const g = new THREE.BufferGeometry();
    g.setAttribute('position', new THREE.Float32BufferAttribute(P, 3)); g.setAttribute('normal', new THREE.Float32BufferAttribute(Nn, 3)); g.setAttribute('uv', new THREE.Float32BufferAttribute(U, 2)); g.setIndex(I);
    return g;
  }
  function palmFronds(topX, topY, seed) {
    const r = S.rng(seed), P = [], Nn = [], U = [], I = [];
    for (let f = 0; f < 11; f++) {
      const a = (f / 11) * Math.PI * 2 + r() * 0.3, ca = Math.cos(a), sa = Math.sin(a), len = 3.6 + r() * 1.2, lift = 0.6 + r() * 0.6, w = 0.85;
      const segs = 4, b = P.length / 3;
      for (let s = 0; s <= segs; s++) {
        const t = s / segs, d = len * t, y = topY + lift * Math.sin(t * Math.PI * 0.6) - t * t * 2.1;
        const x = topX + ca * d, z = sa * d;
        P.push(x - sa * w / 2, y, z + ca * w / 2, x + sa * w / 2, y, z - ca * w / 2); Nn.push(0, 1, 0, 0, 1, 0); U.push(0, t, 1, t);
        if (s < segs) { const k = b + s * 2; I.push(k, k + 1, k + 2, k + 1, k + 3, k + 2); }
      }
    }
    const g = new THREE.BufferGeometry();
    g.setAttribute('position', new THREE.Float32BufferAttribute(P, 3)); g.setAttribute('normal', new THREE.Float32BufferAttribute(Nn, 3)); g.setAttribute('uv', new THREE.Float32BufferAttribute(U, 2)); g.setIndex(I);
    return g;
  }
  const kinds = {
    broad: { trunk: trunk(3.6, 0.34, 0.2, 0, 2), leaves: cardCloud(26, 0, 5.4, 0, 3.0, 2.2, 3.0, 2.7, 1), mat: leafMat(leafTex) },
    flower: { trunk: trunk(3.2, 0.32, 0.2, 0, 2), leaves: cardCloud(26, 0, 4.9, 0, 3.3, 1.9, 3.3, 2.7, 2), mat: leafMat(flowerTex) },
    pine: { trunk: trunk(18, 0.42, 0.12, 0, 3), leaves: pineCards(18, 3), mat: leafMat(needleTex, { roughness: 0.85 }) },
    palm: { trunk: trunk(8.5, 0.28, 0.2, 1.4, 6), leaves: palmFronds(1.4, 8.4, 4), mat: leafMat(frondTex, { alphaTest: 0.35 }) },
    bush: { trunk: null, leaves: cardCloud(16, 0, 0.9, 0, 1.4, 0.9, 1.4, 1.6, 5), mat: leafMat(leafTex, { roughness: 0.85 }) }
  };
  for (const k of Object.values(kinds)) { keep(k.leaves); if (k.trunk) keep(k.trunk); }
  const spots = { broad: [], flower: [], pine: [], palm: [], bush: [] };
  const addTree = (x, z, kind) => { const y = height(x, z); if (y < 0.6) return; spots[kind].push([x, y, z]); };
  const dens = q.trees;
  for (let i = 0; i < 1400 * dens; i++) {
    const s = rnd() * T.length, side = rnd() < 0.5 ? -1 : 1, off = WALL + 5 + Math.pow(rnd(), 1.5) * 110;
    const p = S.pointAt(s, side * off);
    if (inCity(p.x, p.z) && rnd() < 0.85) continue;
    if (!free(p.x, p.z, WALL + 4)) continue;
    const coastal = p.x > S.coastX(p.z) - 120, a = rnd();
    addTree(p.x, p.z, coastal ? (a < 0.45 ? 'palm' : a < 0.75 ? 'flower' : 'bush') : (a < 0.3 ? 'broad' : a < 0.5 ? 'flower' : a < 0.72 ? 'pine' : 'bush'));
  }
  for (let i = 0; i < 1600 * dens; i++) {
    const isl = i < 260 * dens, x = isl ? 560 + (rnd() - 0.5) * 520 : -1250 + rnd() * 1300, z = isl ? 120 + (rnd() - 0.5) * 520 : -1350 + rnd() * 2600;
    if (inCity(x, z) || !free(x, z, WALL + 10)) continue;
    if (!isl && x > S.coastX(z) - 30) continue;
    const y = height(x, z); if (y > 70 && rnd() < 0.7) continue;
    const a = rnd();
    addTree(x, z, isl ? (a < 0.5 ? 'palm' : 'bush') : (a < 0.35 ? 'broad' : a < 0.5 ? 'flower' : a < 0.8 ? 'pine' : 'bush'));
  }
  const treeMeshes = [];
  {
    const qq = new THREE.Quaternion(), e = new THREE.Euler(), v = new THREE.Vector3(), sc = new THREE.Vector3(), M = new THREE.Matrix4(), tint = new THREE.Color();
    for (const [kind, list] of Object.entries(spots)) {
      if (!list.length) continue;
      const k = kinds[kind];
      const leaves = new THREE.InstancedMesh(k.leaves, k.mat, list.length);
      const tr = k.trunk ? new THREE.InstancedMesh(k.trunk, barkMat, list.length) : null;
      list.forEach(([x, y, z], i) => {
        const s = kind === 'pine' ? 0.7 + rnd() * 0.6 : kind === 'bush' ? 0.7 + rnd() * 0.9 : 0.8 + rnd() * 0.55;
        qq.setFromEuler(e.set((rnd() - 0.5) * 0.06, rnd() * 6.28, (rnd() - 0.5) * 0.06));
        M.compose(v.set(x, y - 0.15, z), qq, sc.set(s, s * (0.9 + rnd() * 0.2), s));
        leaves.setMatrixAt(i, M); if (tr) tr.setMatrixAt(i, M);
        tint.setHSL(0, 0, 0.82 + rnd() * 0.3); if (kind !== 'flower') tint.offsetHSL((rnd() - 0.5) * 0.04, 0, 0);
        leaves.setColorAt(i, tint);
      });
      for (const m of [leaves, tr]) if (m) { m.castShadow = !!q.shadow && q.treeShadows; m.receiveShadow = !!q.shadow; m.computeBoundingSphere(); group.add(m); treeMeshes.push(m); }
    }
  }

  // grass clumps near the road, chunked for culling
  const grassGroup = new THREE.Group(); group.add(grassGroup);
  if (q.grass > 0) {
    const bladeTex = keep(TX.grassBladeTexture());
    const P = [], Nn = [], U = [], I = [];
    for (let k = 0; k < 3; k++) {
      const a = k * Math.PI / 3, ca = Math.cos(a) * 0.55, sa = Math.sin(a) * 0.55, b = P.length / 3;
      P.push(-ca, 0, -sa, ca, 0, sa, ca, 0.75, sa, -ca, 0.75, -sa); for (let t = 0; t < 4; t++) Nn.push(0, 1, 0);
      U.push(0, 0, 1, 0, 1, 1, 0, 1); I.push(b, b + 1, b + 2, b, b + 2, b + 3);
    }
    const gg = keep(new THREE.BufferGeometry());
    gg.setAttribute('position', new THREE.Float32BufferAttribute(P, 3)); gg.setAttribute('normal', new THREE.Float32BufferAttribute(Nn, 3)); gg.setAttribute('uv', new THREE.Float32BufferAttribute(U, 2)); gg.setIndex(I);
    const gm = keep(new THREE.MeshStandardMaterial({ map: bladeTex, alphaTest: 0.42, side: THREE.DoubleSide, roughness: 1, alphaToCoverage: !!q.msaa }));
    const farG = q.grassFar.toFixed(1);
    gm.onBeforeCompile = sh => {
      sh.uniforms.uTime = timeUniform;
      sh.vertexShader = 'uniform float uTime;\n' + sh.vertexShader.replace('#include <begin_vertex>', `#include <begin_vertex>
        vec4 gw = modelMatrix * instanceMatrix * vec4(0.0, 0.0, 0.0, 1.0);
        float gd = distance(gw.xz, cameraPosition.xz);
        float gk = smoothstep(${farG}, ${farG} * 0.55, gd);
        float gs = sin(uTime * 2.2 + gw.x * 0.21 + gw.z * 0.17) * 0.12 * position.y;
        transformed.x += gs; transformed.z += gs * 0.6;
        transformed *= gk;`);
    };
    const CH = 60, per = Math.ceil(q.grass / CH), M = new THREE.Matrix4(), qq = new THREE.Quaternion(), e = new THREE.Euler(), v = new THREE.Vector3(), sc = new THREE.Vector3(), c = new THREE.Color();
    for (let ch = 0; ch < CH; ch++) {
      const mesh = new THREE.InstancedMesh(gg, gm, per); let k = 0;
      for (let t = 0; t < per * 3 && k < per; t++) {
        const s = (ch + rnd()) / CH * T.length, side = rnd() < 0.5 ? -1 : 1, off = RH + 2.6 + Math.pow(rnd(), 1.3) * 62;
        const p = S.pointAt(s, side * off);
        if (inCity(p.x, p.z) || p.x > S.coastX(p.z) - 55) continue;
        const y = height(p.x, p.z); if (y < 1.2) continue;
        const slope = Math.abs(height(p.x + 1, p.z) - y) + Math.abs(height(p.x, p.z + 1) - y); if (slope > 0.9) continue;
        const sz = 0.7 + rnd() * 0.8;
        qq.setFromEuler(e.set(0, rnd() * 6.28, 0)); M.compose(v.set(p.x, y - 0.05, p.z), qq, sc.set(sz, sz * (0.7 + rnd() * 0.7), sz));
        mesh.setMatrixAt(k, M); c.setHSL(0.22 + rnd() * 0.06, 0.35 + rnd() * 0.2, 0.55 + rnd() * 0.3); mesh.setColorAt(k, c); k++;
      }
      mesh.count = k; mesh.receiveShadow = !!q.shadow; mesh.computeBoundingSphere();
      if (k) grassGroup.add(mesh); else mesh.dispose();
    }
  }

  // rocks on hills, the island and along the shore
  if (q.rocks > 0) {
    const rg = keep(new THREE.IcosahedronGeometry(1, 3)); const rp = rg.attributes.position, nf = TX.makeFbm(3, 4, 501);
    for (let i = 0; i < rp.count; i++) { v3.fromBufferAttribute(rp, i); const d = 0.7 + nf((v3.x + 1.5) / 3 % 1, (v3.z + v3.y + 3) / 6 % 1) * 0.6; v3.multiplyScalar(d); v3.y *= 0.65; rp.setXYZ(i, v3.x, v3.y, v3.z); }
    rg.computeVertexNormals();
    const rm = keep(new THREE.MeshStandardMaterial({ map: tex.rock.map, normalMap: tex.rock.normalMap, roughness: 0.85, color: 0xb0a89e }));
    const rocks = new THREE.InstancedMesh(rg, rm, q.rocks), M = new THREE.Matrix4(), qq = new THREE.Quaternion(), e = new THREE.Euler(), v = new THREE.Vector3(), sc = new THREE.Vector3();
    let k = 0;
    for (let t = 0; t < q.rocks * 6 && k < q.rocks; t++) {
      const mode = rnd();
      let x, z;
      if (mode < 0.35) { const zz = -1300 + rnd() * 2500; x = S.coastX(zz) - 20 + rnd() * 60; z = zz; }
      else if (mode < 0.55) { x = 560 + (rnd() - 0.5) * 480; z = 120 + (rnd() - 0.5) * 480; }
      else { x = -1250 + rnd() * 1250; z = -1350 + rnd() * 2600; }
      if (!free(x, z, WALL + 6) || inCity(x, z)) continue;
      const y = height(x, z); if (mode >= 0.55 && y < 18) continue; if (y < -1.5) continue;
      const s = mode < 0.35 ? 0.6 + rnd() * 2.2 : 0.8 + rnd() * 4;
      qq.setFromEuler(e.set(rnd() * 0.5, rnd() * 6.28, rnd() * 0.5)); M.compose(v.set(x, y - s * 0.25, z), qq, sc.set(s * (0.8 + rnd() * 0.6), s, s * (0.8 + rnd() * 0.6)));
      rocks.setMatrixAt(k++, M);
    }
    rocks.count = k; rocks.castShadow = !!q.shadow; rocks.receiveShadow = !!q.shadow; rocks.computeBoundingSphere(); group.add(rocks);
  }

  // sail boats
  const boats = [];
  {
    const hullM = keep(new THREE.MeshStandardMaterial({ color: 0xf4f4f2, roughness: 0.35 })), sailM = keep(new THREE.MeshStandardMaterial({ color: 0xf7f7f2, side: THREE.DoubleSide, roughness: 0.8 }));
    const hullG = keep(new THREE.BoxGeometry(2.2, 0.9, 7)), sg = keep(new THREE.BufferGeometry()); sg.setAttribute('position', new THREE.Float32BufferAttribute([0, 1, -2.4, 0, 10, 0.4, 0, 1, 2.6], 3)); sg.computeVertexNormals();
    for (let i = 0; i < 14; i++) {
      const bt = new THREE.Group();
      const hull = new THREE.Mesh(hullG, hullM); hull.position.y = 0.3; bt.add(hull); bt.add(new THREE.Mesh(sg, sailM));
      let x, z, tries = 0; do { x = 160 + rnd() * 900; z = -1100 + rnd() * 2200; } while (S.rawHeight(x, z) > -2 && tries++ < 50);
      bt.position.set(x, 0.2, z); bt.rotation.y = rnd() * 6.28; bt.userData.ph = rnd() * 6.28;
      group.add(bt); boats.push(bt);
    }
  }

  // hide grass and small things from the sea reflection pass to keep it cheap
  if (q.waterReflect) {
    const orig = water.onBeforeRender;
    water.onBeforeRender = function (...a) { const gv = grassGroup.visible; grassGroup.visible = false; orig.apply(this, a); grassGroup.visible = gv; };
  }

  ctx.scene.add(group);
  const shadowSnap = new THREE.Vector3();
  return {
    group, sun, water, grassGroup, treeMeshes, sky, clouds,
    update(dt, t, focus, cam) {
      timeUniform.value = t;
      if (water.material.uniforms && water.material.uniforms.time) water.material.uniforms.time.value = t * 0.6;
      else if (waterNormals.offset) { waterNormals.offset.x = t * 0.004; waterNormals.offset.y = t * 0.0025; }
      sky.position.copy(cam.position); clouds.position.x = cam.position.x; clouds.position.z = cam.position.z;
      for (const b of boats) { b.position.y = 0.2 + Math.sin(t * 1.1 + b.userData.ph) * 0.15; b.rotation.z = Math.sin(t * 0.9 + b.userData.ph) * 0.05; }
      if (q.shadow) {
        // keep the shadow map centred ahead of the player, snapped to texels to stop shimmering
        const texel = (q.shadowRange * 2) / q.shadow;
        shadowSnap.set(Math.round(focus.x / texel) * texel, focus.y, Math.round(focus.z / texel) * texel);
        sun.target.position.copy(shadowSnap); sun.position.copy(sunDir).multiplyScalar(400).add(shadowSnap);
      }
    },
    dispose() {
      ctx.scene.remove(group);
      group.traverse(o => { if (o.isInstancedMesh) o.dispose(); });
      for (const d of disposables) d.dispose && d.dispose();
      if (q.waterReflect && water.material.uniforms.mirrorSampler) { const rt = water.material.uniforms.mirrorSampler.value; rt && rt.dispose && rt.dispose(); }
    }
  };
}
const v3 = new THREE.Vector3();
