// Apex Coast Mobile: rendering, input, sound, HUD and game flow.
(function () {
  'use strict';
  const S = window.ApexSim, T = S.track, RH = S.ROAD_HALF, WALL = S.WALL;
  const $ = id => document.getElementById(id);
  const { clamp, lerp, smooth } = S;
  const isTouch = matchMedia('(pointer:coarse)').matches || 'ontouchstart' in window;

  // ---------- saved settings and records ----------
  const STORE = 'apexcoast.web.v1';
  let save = { car: 'vexa', laps: 3, diff: 'normal', autoGas: false, sound: true, best: {} };
  try { Object.assign(save, JSON.parse(localStorage.getItem(STORE) || '{}')); } catch (e) {}
  const persist = () => { try { localStorage.setItem(STORE, JSON.stringify(save)); } catch (e) {} };

  // ---------- renderer ----------
  const canvas = $('gl');
  const dpr = window.devicePixelRatio || 1;
  const renderer = new THREE.WebGLRenderer({ canvas, antialias: dpr < 2, powerPreference: 'high-performance' });
  let pixelRatio = Math.min(dpr, isTouch ? 1.5 : 2);
  renderer.setPixelRatio(pixelRatio);
  const scene = new THREE.Scene();
  const HORIZON = new THREE.Color(0xcfe5f2);
  scene.fog = new THREE.Fog(HORIZON, 160, 1500);
  scene.background = HORIZON;
  const camera = new THREE.PerspectiveCamera(60, 1, 0.3, 3200);

  scene.add(new THREE.HemisphereLight(0xd8ecff, 0x55703c, 0.75));
  const sun = new THREE.DirectionalLight(0xfff1d6, 0.95);
  sun.position.set(380, 420, 140); scene.add(sun);

  function resize() {
    const w = window.innerWidth, h = window.innerHeight;
    renderer.setSize(w, h, false);
    camera.aspect = w / h; camera.updateProjectionMatrix();
    sizeMap();
  }

  // ---------- canvas textures ----------
  function canvasTex(w, h, draw, repeat) {
    const c = document.createElement('canvas'); c.width = w; c.height = h;
    draw(c.getContext('2d'), w, h);
    const t = new THREE.CanvasTexture(c);
    if (repeat) { t.wrapS = t.wrapT = THREE.RepeatWrapping; }
    t.anisotropy = Math.min(8, renderer.capabilities.getMaxAnisotropy());
    return t;
  }
  const R = S.rng(42);
  function noise(g, w, h, base, amt, n) {
    g.fillStyle = base; g.fillRect(0, 0, w, h);
    for (let i = 0; i < n; i++) { const v = (R() - 0.5) * amt; g.fillStyle = v > 0 ? `rgba(255,255,255,${v})` : `rgba(0,0,0,${-v})`; g.fillRect(R() * w, R() * h, 1 + R() * 2, 1 + R() * 2); }
  }
  const roadTex = canvasTex(256, 512, (g, w, h) => {
    noise(g, w, h, '#45484d', 0.22, 9000);
    g.fillStyle = '#f2f2ee'; g.fillRect(w * 0.035, 0, w * 0.022, h); g.fillRect(w * 0.943, 0, w * 0.022, h);
    g.fillStyle = 'rgba(240,240,230,.92)';
    for (const u of [1 / 3, 2 / 3]) g.fillRect(w * u - 3, 0, 6, h * 0.42);
    g.fillStyle = 'rgba(0,0,0,.10)'; g.fillRect(w * 0.18, 0, w * 0.09, h); g.fillRect(w * 0.73, 0, w * 0.09, h);
  }, true);
  const kerbTex = canvasTex(64, 128, (g, w, h) => { g.fillStyle = '#e22d2d'; g.fillRect(0, 0, w, h); g.fillStyle = '#f5f5f5'; g.fillRect(0, 0, w, h / 2); }, true);
  const checkerTex = canvasTex(128, 32, (g, w, h) => { for (let x = 0; x < 16; x++) for (let y = 0; y < 4; y++) { g.fillStyle = (x + y) % 2 ? '#111' : '#f4f4f4'; g.fillRect(x * 8, y * 8, 8, 8); } });
  const bannerTex = canvasTex(512, 64, (g, w, h) => {
    g.fillStyle = '#0b4f5e'; g.fillRect(0, 0, w, h); g.fillStyle = '#e0303a'; g.fillRect(0, h - 10, w, 10);
    g.fillStyle = '#fff'; g.font = '900 40px Archivo, Arial Black, sans-serif'; g.textAlign = 'center'; g.textBaseline = 'middle'; g.fillText('APEX COAST  ·  START / FINISH', w / 2, h / 2 - 4);
  });
  const windowTex = canvasTex(128, 128, (g, w, h) => {
    g.fillStyle = '#d9dde2'; g.fillRect(0, 0, w, h);
    for (let x = 0; x < 4; x++) for (let y = 0; y < 4; y++) {
      g.fillStyle = R() < 0.25 ? '#8fb6cf' : '#3f5a6e'; g.fillRect(x * 32 + 5, y * 32 + 7, 22, 18);
    }
  }, true);
  const smokeTex = canvasTex(64, 64, (g, w, h) => { const gr = g.createRadialGradient(32, 32, 2, 32, 32, 31); gr.addColorStop(0, 'rgba(255,255,255,.9)'); gr.addColorStop(1, 'rgba(255,255,255,0)'); g.fillStyle = gr; g.fillRect(0, 0, w, h); });
  const shadowTex = canvasTex(64, 128, (g, w, h) => { const gr = g.createRadialGradient(32, 64, 4, 32, 64, 62); gr.addColorStop(0, 'rgba(0,0,0,.55)'); gr.addColorStop(1, 'rgba(0,0,0,0)'); g.fillStyle = gr; g.fillRect(0, 0, w, h); });

  // ---------- terrain height lookup (spatial grid over the track) ----------
  const CELL = 40, grid = new Map();
  for (let i = 0; i < T.N; i++) {
    const k = Math.floor(T.x[i] / CELL) + ',' + Math.floor(T.z[i] / CELL);
    (grid.get(k) || grid.set(k, []).get(k)).push(i);
  }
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

  // ---------- world ----------
  function buildWorld() {
    // sky dome
    const skyG = new THREE.SphereGeometry(2800, 24, 12);
    const sc = [], top = new THREE.Color(0x2f86dd), mid = new THREE.Color(0x8cc4ee);
    const pos = skyG.attributes.position;
    for (let i = 0; i < pos.count; i++) {
      const y = pos.getY(i) / 2800, c = new THREE.Color();
      if (y > 0.25) c.copy(mid).lerp(top, Math.min(1, (y - 0.25) / 0.6)); else c.copy(HORIZON).lerp(mid, Math.max(0, y / 0.25));
      sc.push(c.r, c.g, c.b);
    }
    skyG.setAttribute('color', new THREE.Float32BufferAttribute(sc, 3));
    const sky = new THREE.Mesh(skyG, new THREE.MeshBasicMaterial({ vertexColors: true, side: THREE.BackSide, fog: false, depthWrite: false }));
    sky.renderOrder = -1; scene.add(sky); world.sky = sky;
    const sunDisc = new THREE.Mesh(new THREE.CircleGeometry(70, 24), new THREE.MeshBasicMaterial({ color: 0xfff6dc, fog: false }));
    sunDisc.position.copy(sun.position).normalize().multiplyScalar(2600); sunDisc.lookAt(0, 0, 0); sky.add(sunDisc);

    // terrain
    const X0 = -1300, X1 = 1000, Z0 = -1400, Z1 = 1300, STEP = 10;
    const nx = Math.round((X1 - X0) / STEP) + 1, nz = Math.round((Z1 - Z0) / STEP) + 1;
    const P = new Float32Array(nx * nz * 3), C = new Float32Array(nx * nz * 3);
    const cSand = new THREE.Color(0xe9d49c), cWet = new THREE.Color(0x6fc6c2), cDeep = new THREE.Color(0x1b6d8a), cGrass = new THREE.Color(0x6f9e45),
      cGrass2 = new THREE.Color(0x4f7f35), cHill = new THREE.Color(0x3f6b2f), cDirt = new THREE.Color(0x8a7a58), cRock = new THREE.Color(0x5b5048), c = new THREE.Color();
    for (let iz = 0; iz < nz; iz++) for (let ix = 0; ix < nx; ix++) {
      const x = X0 + ix * STEP, z = Z0 + iz * STEP, k = (iz * nx + ix) * 3;
      const h = height(x, z); P[k] = x; P[k + 1] = h; P[k + 2] = z;
      const n = nearestTrack(x, z);
      const v = Math.sin(x * 0.031 + z * 0.017) * 0.5 + Math.sin(x * 0.11 - z * 0.07) * 0.25;
      if (h < -0.4) c.copy(cWet).lerp(cDeep, clamp(-h / 7, 0, 1));
      else if (h < 1.0 && x > S.coastX(z) - 45) c.copy(cSand);
      else {
        c.copy(cGrass).lerp(cGrass2, clamp(0.5 + v, 0, 1)).lerp(cHill, clamp(h / 30, 0, 0.6));
        if (h > 34) c.lerp(cRock, clamp((h - 34) / 25, 0, 0.8));
      }
      if (n && n.d < RH + 3.5) c.lerp(cDirt, 0.65);
      C[k] = c.r; C[k + 1] = c.g; C[k + 2] = c.b;
    }
    const idx = [];
    for (let iz = 0; iz < nz - 1; iz++) for (let ix = 0; ix < nx - 1; ix++) {
      const a = iz * nx + ix, b = a + 1, d = a + nx, e = d + 1;
      idx.push(a, d, b, b, d, e);
    }
    const tg = new THREE.BufferGeometry();
    tg.setAttribute('position', new THREE.BufferAttribute(P, 3));
    tg.setAttribute('color', new THREE.BufferAttribute(C, 3));
    tg.setIndex(idx); tg.computeVertexNormals();
    scene.add(new THREE.Mesh(tg, new THREE.MeshLambertMaterial({ vertexColors: true })));

    // sea
    const sea = new THREE.Mesh(new THREE.PlaneGeometry(7000, 7000), new THREE.MeshPhongMaterial({ color: 0x1d86b4, specular: 0x9ab4c4, shininess: 60, transparent: true, opacity: 0.82 }));
    sea.rotation.x = -Math.PI / 2; sea.position.y = 0.25; scene.add(sea);

    // road ribbon
    const N = T.N, rp = [], ru = [], ri = [];
    for (let i = 0; i <= N; i++) {
      const j = i % N, x = T.x[j], z = T.z[j], y = T.y[j] + 0.07, rx = -T.tz[j], rz = T.tx[j];
      rp.push(x - rx * RH, y, z - rz * RH, x + rx * RH, y, z + rz * RH);
      const v = i * T.step / 14;
      ru.push(0, v, 1, v);
      if (i < N) { const a = i * 2; ri.push(a, a + 1, a + 2, a + 1, a + 3, a + 2); }
    }
    const rg = new THREE.BufferGeometry();
    rg.setAttribute('position', new THREE.Float32BufferAttribute(rp, 3));
    rg.setAttribute('uv', new THREE.Float32BufferAttribute(ru, 2));
    rg.setIndex(ri); rg.computeVertexNormals();
    const roadMesh = new THREE.Mesh(rg, new THREE.MeshLambertMaterial({ map: roadTex }));
    scene.add(roadMesh);

    // kerbs on bends, both sides
    const kp = [], ku = [], ki = [];
    for (const side of [-1, 1]) {
      let run = false, base = 0;
      for (let i = 0; i <= N; i++) {
        const j = i % N, on = Math.abs(T.curv[j]) > 1 / 110;
        if (!on) { run = false; continue; }
        const x = T.x[j], z = T.z[j], y = T.y[j] + 0.1, rx = -T.tz[j], rz = T.tx[j];
        const a0 = side * RH, a1 = side * (RH + 1.3);
        const v = i * T.step / 4;
        if (!run) { run = true; base = kp.length / 3; }
        else { const a = kp.length / 3 - 2; ki.push(a, a + 1, a + 2, a + 1, a + 3, a + 2); }
        kp.push(x + rx * a0, y, z + rz * a0, x + rx * a1, y + 0.05, z + rz * a1);
        ku.push(0, v, 1, v);
      }
    }
    const kg = new THREE.BufferGeometry();
    kg.setAttribute('position', new THREE.Float32BufferAttribute(kp, 3));
    kg.setAttribute('uv', new THREE.Float32BufferAttribute(ku, 2));
    kg.setIndex(ki); kg.computeVertexNormals();
    scene.add(new THREE.Mesh(kg, new THREE.MeshLambertMaterial({ map: kerbTex, side: THREE.DoubleSide })));

    // guard rails
    const gp = [], gi = [], gc = [];
    const railCol = new THREE.Color(0xc9ced3), railCol2 = new THREE.Color(0xd8343c);
    for (const side of [-1, 1]) {
      const start = gp.length / 3;
      for (let i = 0; i <= N; i++) {
        const j = i % N, rx = -T.tz[j], rz = T.tx[j], d = side * (WALL + 1.1);
        const x = T.x[j] + rx * d, z = T.z[j] + rz * d, y = T.y[j];
        gp.push(x, y + 0.35, z, x, y + 0.95, z);
        const cc = (Math.abs(T.curv[j]) > 1 / 110 && (i >> 2) % 2) ? railCol2 : railCol;
        gc.push(cc.r, cc.g, cc.b, cc.r, cc.g, cc.b);
        if (i < N) { const a = start + i * 2; gi.push(a, a + 1, a + 2, a + 1, a + 3, a + 2); }
      }
    }
    const gg = new THREE.BufferGeometry();
    gg.setAttribute('position', new THREE.Float32BufferAttribute(gp, 3));
    gg.setAttribute('color', new THREE.Float32BufferAttribute(gc, 3));
    gg.setIndex(gi); gg.computeVertexNormals();
    scene.add(new THREE.Mesh(gg, new THREE.MeshLambertMaterial({ vertexColors: true, side: THREE.DoubleSide })));
    // rail posts
    const postG = new THREE.BoxGeometry(0.14, 1.0, 0.14); postG.translate(0, 0.5, 0);
    const posts = new THREE.InstancedMesh(postG, new THREE.MeshLambertMaterial({ color: 0x7d858c }), Math.ceil(N / 2) * 2);
    const m4 = new THREE.Matrix4(); let pc = 0;
    for (const side of [-1, 1]) for (let i = 0; i < N; i += 2) {
      const rx = -T.tz[i], rz = T.tx[i], d = side * (WALL + 1.15);
      m4.makeTranslation(T.x[i] + rx * d, T.y[i], T.z[i] + rz * d); posts.setMatrixAt(pc++, m4);
    }
    posts.count = pc; scene.add(posts);

    // start line and gantry
    const s0 = S.pointAt(0, 0);
    const line = new THREE.Mesh(new THREE.PlaneGeometry(RH * 2, 2), new THREE.MeshBasicMaterial({ map: checkerTex }));
    line.rotation.set(-Math.PI / 2, 0, s0.head); line.position.set(s0.x, s0.y + 0.09, s0.z); scene.add(line);
    const gantry = new THREE.Group();
    const pillarM = new THREE.MeshLambertMaterial({ color: 0x24343a });
    for (const sd of [-1, 1]) { const p = new THREE.Mesh(new THREE.BoxGeometry(0.6, 7.5, 0.6), pillarM); p.position.set(sd * (RH + 2.2), 3.75, 0); gantry.add(p); }
    const ban = new THREE.Mesh(new THREE.BoxGeometry(RH * 2 + 5, 1.6, 0.4), [pillarM, pillarM, pillarM, pillarM, new THREE.MeshBasicMaterial({ map: bannerTex }), new THREE.MeshBasicMaterial({ map: bannerTex })]);
    ban.position.y = 7; gantry.add(ban);
    gantry.position.set(s0.x, s0.y, s0.z); gantry.rotation.y = s0.head; scene.add(gantry);

    buildScenery();
  }

  // Merge simple boxes into one mesh (buildings, houses).
  function boxBuilder() {
    const p = [], n = [], uv = [], col = [], ix = [];
    function quad(a, b, c, d, nn, uw, vh, color) {
      const base = p.length / 3;
      for (const v of [a, b, c, d]) { p.push(v[0], v[1], v[2]); n.push(nn[0], nn[1], nn[2]); col.push(color.r, color.g, color.b); }
      uv.push(0, 0, uw, 0, uw, vh, 0, vh);
      ix.push(base, base + 1, base + 2, base, base + 2, base + 3);
    }
    return {
      box(cx, y0, cz, w, h, d, rot, color, roofColor, uScale, vScale) {
        const cs = Math.cos(rot), sn = Math.sin(rot);
        const P = (lx, ly, lz) => [cx + lx * cs + lz * sn, y0 + ly, cz - lx * sn + lz * cs];
        const N = (lx, lz) => [lx * cs + lz * sn, 0, -lx * sn + lz * cs];
        const hw = w / 2, hd = d / 2, uw = w / uScale, ud = d / uScale, vh = h / vScale;
        quad(P(-hw, 0, hd), P(hw, 0, hd), P(hw, h, hd), P(-hw, h, hd), N(0, 1), uw, vh, color);
        quad(P(hw, 0, -hd), P(-hw, 0, -hd), P(-hw, h, -hd), P(hw, h, -hd), N(0, -1), uw, vh, color);
        quad(P(hw, 0, hd), P(hw, 0, -hd), P(hw, h, -hd), P(hw, h, hd), N(1, 0), ud, vh, color);
        quad(P(-hw, 0, -hd), P(-hw, 0, hd), P(-hw, h, hd), P(-hw, h, -hd), N(-1, 0), ud, vh, color);
        quad(P(-hw, h, hd), P(hw, h, hd), P(hw, h, -hd), P(-hw, h, -hd), [0, 1, 0], 0.01, 0.01, roofColor);
      },
      roof(cx, y0, cz, w, d, rh, rot, color) { // gable roof along w
        const cs = Math.cos(rot), sn = Math.sin(rot);
        const P = (lx, ly, lz) => [cx + lx * cs + lz * sn, y0 + ly, cz - lx * sn + lz * cs];
        const hw = w / 2 + 0.4, hd = d / 2 + 0.4;
        const nz1 = [sn * 0.7, 0.7, cs * 0.7], nz2 = [-sn * 0.7, 0.7, -cs * 0.7];
        quad(P(-hw, 0, hd), P(hw, 0, hd), P(hw, rh, 0), P(-hw, rh, 0), nz1, 0.01, 0.01, color);
        quad(P(hw, 0, -hd), P(-hw, 0, -hd), P(-hw, rh, 0), P(hw, rh, 0), nz2, 0.01, 0.01, color);
        const b = p.length / 3, e1 = [cs, 0, -sn];
        for (const v of [P(hw, 0, hd), P(hw, 0, -hd), P(hw, rh, 0), P(-hw, 0, -hd), P(-hw, 0, hd), P(-hw, rh, 0)]) { p.push(...v); n.push(...e1); col.push(color.r * 0.9, color.g * 0.9, color.b * 0.9); uv.push(0, 0); }
        ix.push(b, b + 1, b + 2, b + 3, b + 4, b + 5);
      },
      mesh(mat) {
        const g = new THREE.BufferGeometry();
        g.setAttribute('position', new THREE.Float32BufferAttribute(p, 3));
        g.setAttribute('normal', new THREE.Float32BufferAttribute(n, 3));
        g.setAttribute('uv', new THREE.Float32BufferAttribute(uv, 2));
        g.setAttribute('color', new THREE.Float32BufferAttribute(col, 3));
        g.setIndex(ix);
        return new THREE.Mesh(g, mat);
      }
    };
  }

  function free(x, z, minD) { const n = nearestTrack(x, z); return !n || n.d > minD; }
  const inCity = (x, z) => x < -330 && z > -420 && z < 300;

  function buildScenery() {
    const rnd = S.rng(9);
    // city
    const city = boxBuilder(), taken = [];
    const tints = [0xffffff, 0xe9dccb, 0xd5e3ee, 0xf1e2d2, 0xcfd8d4, 0xe8c9b8].map(c => new THREE.Color(c));
    const roofC = new THREE.Color(0x5c6268);
    for (let tries = 0; tries < 2600 && taken.length < 150; tries++) {
      const x = -360 - rnd() * 420, z = -430 + rnd() * 720;
      const w = 14 + rnd() * 16, d = 14 + rnd() * 16;
      if (!free(x, z, RH + 12 + Math.max(w, d) * 0.72)) continue;
      if (taken.some(b => Math.abs(b[0] - x) < (b[2] + w) / 2 + 4 && Math.abs(b[1] - z) < (b[3] + d) / 2 + 4)) continue;
      const far = clamp((-x - 380) / 300, 0, 1);
      const h = 10 + rnd() * 18 + far * rnd() * 70;
      const y = height(x, z) - 1;
      taken.push([x, z, w, d]);
      city.box(x, y, z, w, h + 1, d, 0, tints[(rnd() * tints.length) | 0], roofC, 8, 7);
    }
    scene.add(city.mesh(new THREE.MeshLambertMaterial({ map: windowTex, vertexColors: true })));
    // tall tower in the city
    const tower = new THREE.Group(), tm = new THREE.MeshLambertMaterial({ color: 0xe3e6e9 });
    const ty = height(-620, -60);
    const shaft = new THREE.Mesh(new THREE.CylinderGeometry(3.2, 5.5, 170, 12), tm); shaft.position.y = 85; tower.add(shaft);
    const pod = new THREE.Mesh(new THREE.CylinderGeometry(11, 9, 14, 16), tm); pod.position.y = 160; tower.add(pod);
    const pod2 = new THREE.Mesh(new THREE.CylinderGeometry(7, 11, 5, 16), new THREE.MeshLambertMaterial({ color: 0x5d7f95 })); pod2.position.y = 169.5; tower.add(pod2);
    const spire = new THREE.Mesh(new THREE.CylinderGeometry(0.4, 1.8, 70, 8), tm); spire.position.y = 207; tower.add(spire);
    tower.position.set(-620, ty, -60); scene.add(tower);

    // houses on the hills
    const town = boxBuilder();
    const walls = [0xf6f3ea, 0xf2e6c9, 0xdde7ee, 0xf3d9d2, 0xe2ead6].map(c => new THREE.Color(c));
    const roofs = [0xb2453a, 0x5d6870, 0x8a4f3a, 0x37474f].map(c => new THREE.Color(c));
    for (let i = 0, made = 0; i < 1500 && made < 110; i++) {
      const x = -1100 + rnd() * 1050, z = -1200 + rnd() * 2350;
      if (inCity(x, z) || x > S.coastX(z) - 60 || !free(x, z, RH + 22)) continue;
      const y = height(x, z); if (y < 1) continue;
      const w = 8 + rnd() * 5, d = 6 + rnd() * 3, h = 3.2 + rnd() * 2.5, r = rnd() * Math.PI;
      town.box(x, y - 0.5, z, w, h + 0.5, d, r, walls[(rnd() * walls.length) | 0], walls[0], 100, 100);
      town.roof(x, y + h, z, w, d, 2.2, r, roofs[(rnd() * roofs.length) | 0]);
      made++;
    }
    scene.add(town.mesh(new THREE.MeshLambertMaterial({ vertexColors: true })));

    // trees: red-flowering coastal trees, tall pines and bushes
    const crownG = new THREE.IcosahedronGeometry(1, 1).toNonIndexed();
    const cc = [], greens = [0x2f5d2a, 0x3b6e31, 0x26502a].map(c => new THREE.Color(c)), reds = [0xd12a2a, 0xb81f2a, 0xe0433a].map(c => new THREE.Color(c));
    for (let i = 0; i < crownG.attributes.position.count; i += 3) {
      const col = rnd() < 0.42 ? reds[(rnd() * 3) | 0] : greens[(rnd() * 3) | 0];
      for (let k = 0; k < 3; k++) cc.push(col.r, col.g, col.b);
    }
    crownG.setAttribute('color', new THREE.Float32BufferAttribute(cc, 3)); crownG.computeVertexNormals();
    const greenG = new THREE.IcosahedronGeometry(1, 1).toNonIndexed(); greenG.computeVertexNormals();
    const trunkG = new THREE.CylinderGeometry(0.35, 0.5, 1, 6); trunkG.translate(0, 0.5, 0);
    const pineG = new THREE.ConeGeometry(1, 1, 7); pineG.translate(0, 0.5, 0);
    const spots = [];
    const addSpot = (x, z, kind) => { const y = height(x, z); if (y < 0.5) return; spots.push([x, y, z, kind]); };
    // along the road
    for (let i = 0; i < 900; i++) {
      const s = rnd() * T.length, side = rnd() < 0.5 ? -1 : 1, off = WALL + 6 + Math.pow(rnd(), 1.6) * 90;
      const p = S.pointAt(s, side * off);
      if (inCity(p.x, p.z) && rnd() < 0.85) continue;
      if (!free(p.x, p.z, WALL + 4)) continue;
      const coastal = p.x > S.coastX(p.z) - 110;
      addSpot(p.x, p.z, coastal ? (rnd() < 0.75 ? 0 : 2) : (rnd() < 0.45 ? 0 : rnd() < 0.6 ? 1 : 2));
    }
    // further out on the hills and the island
    for (let i = 0; i < 900; i++) {
      const isl = i < 160, x = isl ? 560 + (rnd() - 0.5) * 520 : -1250 + rnd() * 1300, z = isl ? 120 + (rnd() - 0.5) * 520 : -1350 + rnd() * 2600;
      if (inCity(x, z) || !free(x, z, WALL + 10)) continue;
      if (!isl && x > S.coastX(z) - 30) continue;
      addSpot(x, z, isl ? 2 : rnd() < 0.5 ? 0 : rnd() < 0.5 ? 1 : 2);
    }
    const count = k => spots.filter(s => s[3] === k).length;
    const crowns = new THREE.InstancedMesh(crownG, new THREE.MeshLambertMaterial({ vertexColors: true, flatShading: true }), count(0));
    const bushes = new THREE.InstancedMesh(greenG, new THREE.MeshLambertMaterial({ color: 0x3d6b30, flatShading: true }), count(2));
    const pines = new THREE.InstancedMesh(pineG, new THREE.MeshLambertMaterial({ color: 0x24472a, flatShading: true }), count(1) * 3);
    const trunks = new THREE.InstancedMesh(trunkG, new THREE.MeshLambertMaterial({ color: 0x5a4330 }), count(0) + count(1));
    const q = new THREE.Quaternion(), e = new THREE.Euler(), v = new THREE.Vector3(), sc = new THREE.Vector3(), M = new THREE.Matrix4();
    let a = 0, b = 0, c2 = 0, t = 0;
    const tint = new THREE.Color();
    for (const [x, y, z, k] of spots) {
      e.set(0, rnd() * 6.28, 0); q.setFromEuler(e);
      if (k === 0) {
        const s = 3.4 + rnd() * 3;
        M.compose(v.set(x, y, z), q, sc.set(1.2, 2.2 + rnd(), 1.2)); trunks.setMatrixAt(t++, M);
        M.compose(v.set(x, y + 2.4 + s * 0.45, z), q, sc.set(s * 1.25, s * 0.75, s * 1.15)); crowns.setMatrixAt(a++, M);
      } else if (k === 1) {
        const hgt = 16 + rnd() * 12;
        M.compose(v.set(x, y, z), q, sc.set(0.8, hgt * 0.5, 0.8)); trunks.setMatrixAt(t++, M);
        for (let L = 0; L < 3; L++) { const w = 3.6 - L * 0.9; M.compose(v.set(x, y + hgt * (0.3 + L * 0.22), z), q, sc.set(w, hgt * 0.28, w)); pines.setMatrixAt(c2++, M); }
      } else {
        const s = 1.6 + rnd() * 2.4;
        M.compose(v.set(x, y + s * 0.5, z), q, sc.set(s * 1.3, s, s * 1.2)); bushes.setMatrixAt(b++, M);
        tint.setHSL(0.27 + rnd() * 0.06, 0.45, 0.6 + rnd() * 0.25); bushes.setColorAt(b - 1, tint);
      }
    }
    [crowns, bushes, pines, trunks].forEach(m => { m.instanceMatrix.needsUpdate = true; scene.add(m); });

    // sail boats
    const boatG = new THREE.Group();
    const hullM = new THREE.MeshLambertMaterial({ color: 0xffffff }), sailM = new THREE.MeshLambertMaterial({ color: 0xf7f7f2, side: THREE.DoubleSide });
    world.boats = [];
    for (let i = 0; i < 12; i++) {
      const bt = new THREE.Group();
      const hull = new THREE.Mesh(new THREE.BoxGeometry(2.2, 0.9, 7), hullM); hull.position.y = 0.3; bt.add(hull);
      const sg = new THREE.BufferGeometry(); sg.setAttribute('position', new THREE.Float32BufferAttribute([0, 1, -2.4, 0, 10, 0.4, 0, 1, 2.6], 3)); sg.computeVertexNormals();
      bt.add(new THREE.Mesh(sg, sailM));
      let x, z; do { x = 160 + rnd() * 900; z = -1100 + rnd() * 2200; } while (S.rawHeight(x, z) > -2);
      bt.position.set(x, 0.2, z); bt.rotation.y = rnd() * 6.28; bt.userData.ph = rnd() * 6.28;
      boatG.add(bt); world.boats.push(bt);
    }
    scene.add(boatG);
  }

  // ---------- cars ----------
  const PROFILES = {
    coupe: { L: 4.6, W: 1.95, r: 0.35, fa: 1.42, ra: -1.38,
      body: [[-2.3, 0.28], [-2.34, 0.6], [-2.26, 0.84], [-1.8, 0.93], [0.95, 0.87], [1.9, 0.73], [2.3, 0.56], [2.33, 0.33], [2.1, 0.24], [-2.1, 0.24]],
      cab: [[-1.78, 0.9], [-1.05, 1.27], [0.05, 1.31], [0.98, 0.88]], cabW: 0.8 },
    mid: { L: 4.5, W: 2.02, r: 0.35, fa: 1.45, ra: -1.35, wing: true,
      body: [[-2.25, 0.3], [-2.3, 0.78], [-1.25, 0.88], [1.2, 0.8], [2.15, 0.55], [2.27, 0.3], [2.0, 0.22], [-2.0, 0.22]],
      cab: [[-1.4, 0.86], [-0.72, 1.17], [0.32, 1.19], [1.28, 0.79]], cabW: 0.76 },
    suv: { L: 4.6, W: 2.0, r: 0.43, fa: 1.45, ra: -1.45, rails: true,
      body: [[-2.3, 0.45], [-2.34, 1.12], [-2.18, 1.17], [1.5, 1.12], [2.24, 0.98], [2.33, 0.52], [2.1, 0.38], [-2.1, 0.38]],
      cab: [[-2.2, 1.14], [-2.12, 1.8], [0.55, 1.82], [1.42, 1.14]], cabW: 0.9 }
  };
  function extrude(pts, width) {
    const sh = new THREE.Shape(); sh.moveTo(pts[0][0], pts[0][1]); for (let i = 1; i < pts.length; i++) sh.lineTo(pts[i][0], pts[i][1]);
    const g = new THREE.ExtrudeGeometry(sh, { depth: width, bevelEnabled: true, bevelThickness: 0.07, bevelSize: 0.06, bevelSegments: 2, curveSegments: 4 });
    g.translate(0, 0, -width / 2); g.rotateY(-Math.PI / 2); g.computeVertexNormals();
    return g;
  }
  const geoCache = {};
  const tyreG = new THREE.CylinderGeometry(1, 1, 1, 18); tyreG.rotateZ(Math.PI / 2);
  const rimG = new THREE.CylinderGeometry(1, 1, 1, 10); rimG.rotateZ(Math.PI / 2);
  const tyreM = new THREE.MeshLambertMaterial({ color: 0x1b1c1e }), rimM = new THREE.MeshPhongMaterial({ color: 0xb9bec4, shininess: 80 });
  const glassM = new THREE.MeshPhongMaterial({ color: 0x18222c, specular: 0x8fa3b5, shininess: 90 });
  const trimM = new THREE.MeshLambertMaterial({ color: 0x202224 }), headM = new THREE.MeshBasicMaterial({ color: 0xfdf6e0 });
  const shadowM = new THREE.MeshBasicMaterial({ map: shadowTex, transparent: true, depthWrite: false });
  const flameM = new THREE.MeshBasicMaterial({ color: 0x5fb8ff, transparent: true, opacity: 0.85, blending: THREE.AdditiveBlending, depthWrite: false });

  function makeCarMesh(spec) {
    const pr = PROFILES[spec.body];
    if (!geoCache[spec.body]) geoCache[spec.body] = { body: extrude(pr.body, pr.W - 0.12), cab: extrude(pr.cab, pr.W * pr.cabW) };
    const gc = geoCache[spec.body];
    const root = new THREE.Group(), tilt = new THREE.Group(); root.add(tilt);
    const paint = new THREE.MeshPhongMaterial({ color: new THREE.Color(spec.paint), specular: 0x666666, shininess: 70 });
    tilt.add(new THREE.Mesh(gc.body, paint));
    tilt.add(new THREE.Mesh(gc.cab, glassM));
    // roof strip in body colour
    const roof = new THREE.Mesh(new THREE.BoxGeometry(pr.W * pr.cabW * 0.92, 0.06, 0.9), paint);
    const cy = Math.max(...pr.cab.map(p => p[1])); roof.position.set(0, cy + 0.04, (pr.cab[1][0] + pr.cab[2][0]) / 2); tilt.add(roof);
    // lights and trim
    const tail = new THREE.MeshBasicMaterial({ color: 0x8a1014 });
    const rearY = pr.body[2][1] - 0.12, frontY = pr.body[pr.body.length - 4][1] - 0.04;
    for (const sd of [-1, 1]) {
      const tl = new THREE.Mesh(new THREE.BoxGeometry(0.5, 0.12, 0.08), tail); tl.position.set(sd * (pr.W / 2 - 0.35), rearY, -pr.L / 2 - 0.02); tilt.add(tl);
      const hl = new THREE.Mesh(new THREE.BoxGeometry(0.42, 0.12, 0.08), headM); hl.position.set(sd * (pr.W / 2 - 0.35), frontY, pr.L / 2 + 0.0); tilt.add(hl);
    }
    const diff = new THREE.Mesh(new THREE.BoxGeometry(pr.W * 0.75, 0.16, 0.12), trimM); diff.position.set(0, pr.body[0][1] + 0.05, -pr.L / 2 - 0.02); tilt.add(diff);
    if (pr.wing) {
      const wing = new THREE.Mesh(new THREE.BoxGeometry(pr.W * 0.9, 0.06, 0.42), trimM); wing.position.set(0, 1.08, -pr.L / 2 + 0.3); tilt.add(wing);
      for (const sd of [-1, 1]) { const st = new THREE.Mesh(new THREE.BoxGeometry(0.06, 0.25, 0.12), trimM); st.position.set(sd * 0.55, 0.94, -pr.L / 2 + 0.32); tilt.add(st); }
    }
    if (pr.rails) for (const sd of [-1, 1]) { const rl = new THREE.Mesh(new THREE.BoxGeometry(0.07, 0.07, 2.2), trimM); rl.position.set(sd * 0.72, 1.87, -0.75); tilt.add(rl); }
    // wheels
    const wheels = [];
    for (const [z, front] of [[pr.fa, true], [pr.ra, false]]) for (const sd of [-1, 1]) {
      const pivot = new THREE.Group(); pivot.position.set(sd * (pr.W / 2 - 0.17), pr.r, z);
      const spin = new THREE.Group(); pivot.add(spin);
      const ty = new THREE.Mesh(tyreG, tyreM); ty.scale.set(0.27, pr.r, pr.r); spin.add(ty);
      const rim = new THREE.Mesh(rimG, rimM); rim.scale.set(0.29, pr.r * 0.66, pr.r * 0.66); spin.add(rim);
      const spoke = new THREE.Mesh(new THREE.BoxGeometry(0.3, pr.r * 1.2, 0.08), trimM); spin.add(spoke);
      tilt.add(pivot); wheels.push({ pivot, spin, front });
    }
    const flame = new THREE.Mesh(new THREE.ConeGeometry(0.16, 0.9, 8), flameM);
    flame.rotation.x = -Math.PI / 2; flame.position.set(0, pr.body[0][1] + 0.1, -pr.L / 2 - 0.5); flame.visible = false; tilt.add(flame);
    const sh = new THREE.Mesh(new THREE.PlaneGeometry(pr.W * 1.5, pr.L * 1.35), shadowM); sh.rotation.x = -Math.PI / 2; sh.position.y = 0.04; root.add(sh);
    scene.add(root);
    return { root, tilt, wheels, tail, flame, paint };
  }
  function updateCarMesh(car, m, t) {
    m.root.position.set(car.x, car.y + 0.02, car.z);
    m.root.rotation.set(0, car.h, 0);
    m.tilt.rotation.set(car.pitch, 0, car.roll);
    for (const w of m.wheels) { w.spin.rotation.x = car.wheelSpin; if (w.front) w.pivot.rotation.y = -car.steerS * 0.42; }
    m.tail.color.setHex(car.braking || car.input.brake > 0.3 ? 0xff2a2a : 0x8a1014);
    m.flame.visible = car.nitroOn;
    if (car.nitroOn) m.flame.scale.set(1, 0.8 + Math.random() * 0.6, 1);
  }

  // ---------- smoke particles ----------
  const smoke = [];
  const smokeMat = new THREE.SpriteMaterial({ map: smokeTex, transparent: true, depthWrite: false, opacity: 0.6 });
  for (let i = 0; i < 48; i++) { const s = new THREE.Sprite(smokeMat.clone()); s.visible = false; scene.add(s); smoke.push({ s, life: 0, max: 1, vx: 0, vz: 0 }); }
  let smokeI = 0;
  function puff(x, y, z, color, size) {
    const p = smoke[smokeI++ % smoke.length];
    p.s.position.set(x + (Math.random() - 0.5) * 0.6, y + 0.4, z + (Math.random() - 0.5) * 0.6); p.s.visible = true;
    p.s.material.color.setHex(color); p.life = 0; p.max = 0.9 + Math.random() * 0.5; p.size = size;
    p.vx = (Math.random() - 0.5) * 1.2; p.vz = (Math.random() - 0.5) * 1.2;
  }
  function updateSmoke(dt) {
    for (const p of smoke) {
      if (!p.s.visible) continue;
      p.life += dt; if (p.life > p.max) { p.s.visible = false; continue; }
      const k = p.life / p.max;
      p.s.position.x += p.vx * dt; p.s.position.z += p.vz * dt; p.s.position.y += 0.9 * dt;
      const sz = p.size * (1 + k * 2.5); p.s.scale.set(sz, sz, 1);
      p.s.material.opacity = 0.55 * (1 - k);
    }
  }

  // ---------- sound (Web Audio, synthesised) ----------
  const audio = { ctx: null, on: save.sound };
  function initAudio() {
    if (audio.ctx) { if (audio.ctx.state === 'suspended') audio.ctx.resume().catch(() => {}); return; }
    const AC = window.AudioContext || window.webkitAudioContext; if (!AC) return;
    let ctx; try { ctx = new AC(); } catch (e) { return; }
    audio.ctx = ctx;
    const master = ctx.createGain(); master.gain.value = audio.on ? 0.55 : 0; master.connect(ctx.destination); audio.master = master;
    // engine
    const o1 = ctx.createOscillator(), o2 = ctx.createOscillator(), o3 = ctx.createOscillator();
    o1.type = 'sawtooth'; o2.type = 'square'; o3.type = 'sawtooth';
    const ef = ctx.createBiquadFilter(); ef.type = 'lowpass'; ef.frequency.value = 900; ef.Q.value = 3;
    const eg = ctx.createGain(); eg.gain.value = 0;
    const g2 = ctx.createGain(); g2.gain.value = 0.35;
    o1.connect(ef); o2.connect(g2); g2.connect(ef); o3.connect(ef); ef.connect(eg); eg.connect(master);
    o1.start(); o2.start(); o3.start();
    Object.assign(audio, { o1, o2, o3, ef, eg });
    // noise
    const nb = ctx.createBuffer(1, ctx.sampleRate * 2, ctx.sampleRate), d = nb.getChannelData(0);
    for (let i = 0; i < d.length; i++) d[i] = Math.random() * 2 - 1;
    audio.noiseBuf = nb;
    const mkNoise = (type, f, q) => { const s = ctx.createBufferSource(); s.buffer = nb; s.loop = true; const fl = ctx.createBiquadFilter(); fl.type = type; fl.frequency.value = f; fl.Q.value = q; const g = ctx.createGain(); g.gain.value = 0; s.connect(fl); fl.connect(g); g.connect(master); s.start(); return { g, fl }; };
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
    const g = gearOf(car), rpm = car.rpm || 0;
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
    return 'G' + gI;
  }

  // ---------- input ----------
  const held = new Set(), keys = new Set(), pointers = new Map();
  function padKeyAt(x, y) { const el = document.elementFromPoint(x, y); const b = el && el.closest && el.closest('[data-k]'); return b ? b.dataset.k : null; }
  function refreshPad() {
    held.clear(); for (const k of pointers.values()) if (k) held.add(k);
    document.querySelectorAll('.k').forEach(b => b.classList.toggle('on', held.has(b.dataset.k)));
  }
  const pad = $('pad');
  pad.addEventListener('pointerdown', e => { const k = padKeyAt(e.clientX, e.clientY); if (!k) return; e.preventDefault(); initAudio(); pointers.set(e.pointerId, k); refreshPad(); if (k === 'drift' || k === 'nitro') { } });
  window.addEventListener('pointermove', e => { if (!pointers.has(e.pointerId)) return; const k = padKeyAt(e.clientX, e.clientY); if (k !== pointers.get(e.pointerId)) { pointers.set(e.pointerId, k); refreshPad(); } }, { passive: true });
  const lift = e => { if (pointers.delete(e.pointerId)) refreshPad(); };
  window.addEventListener('pointerup', lift); window.addEventListener('pointercancel', lift);
  window.addEventListener('blur', () => { pointers.clear(); keys.clear(); refreshPad(); });
  document.addEventListener('contextmenu', e => e.preventDefault());
  const KEYMAP = { ArrowLeft: 'left', KeyA: 'left', ArrowRight: 'right', KeyD: 'right', ArrowUp: 'gas', KeyW: 'gas', ArrowDown: 'brake', KeyS: 'brake', Space: 'drift', ShiftLeft: 'nitro', ShiftRight: 'nitro', KeyN: 'nitro' };
  window.addEventListener('keydown', e => {
    if (KEYMAP[e.code]) { keys.add(KEYMAP[e.code]); e.preventDefault(); initAudio(); }
    if (e.repeat) return;
    if (e.code === 'KeyC') cycleCam();
    if (e.code === 'KeyR') resetPlayer();
    if (e.code === 'KeyP' || e.code === 'Escape') { if (game.mode === 'race') pause(); else if (game.mode === 'paused') resume(); }
  });
  window.addEventListener('keyup', e => { if (KEYMAP[e.code]) keys.delete(KEYMAP[e.code]); });
  const down = k => held.has(k) || keys.has(k);
  function readInput(car) {
    const i = car.input;
    i.steer = (down('right') ? 1 : 0) - (down('left') ? 1 : 0);
    i.brake = down('brake') ? 1 : 0;
    i.throttle = down('gas') || (save.autoGas && !i.brake) ? 1 : 0;
    i.drift = down('drift');
    i.nitro = down('nitro');
  }

  // ---------- camera ----------
  const cam = { mode: 0, h: 0, pos: new THREE.Vector3(), look: new THREE.Vector3(), shake: 0, orbit: 0 };
  function cycleCam() { cam.mode = (cam.mode + 1) % 3; }
  function setFov(vfov) {
    // in portrait keep a wide enough view sideways
    const a = camera.aspect; let f = vfov;
    if (a < 1) { const hf = 2 * Math.atan(Math.tan(vfov * Math.PI / 360) * 1.45); f = clamp(2 * Math.atan(Math.tan(hf / 2) / a) * 180 / Math.PI, vfov, 100); }
    if (Math.abs(camera.fov - f) > 0.05) { camera.fov = f; camera.updateProjectionMatrix(); }
  }
  function updateCamera(car, dt, snap) {
    const sp = Math.abs(car.vF);
    const velH = Math.hypot(car.vx, car.vz) > 4 && car.vF > 0 ? Math.atan2(car.vx, car.vz) : car.h;
    const targetH = S.wrapAngle(velH + S.wrapAngle(car.h - velH) * 0.6);
    cam.h = snap ? targetH : cam.h + S.wrapAngle(targetH - cam.h) * Math.min(1, dt * 5);
    const fx = Math.sin(cam.h), fz = Math.cos(cam.h);
    let dist, hgt, ahead;
    if (cam.mode === 2) { // bonnet
      const hx = Math.sin(car.h), hz = Math.cos(car.h);
      camera.position.set(car.x + hx * 0.4, car.y + (car.spec.body === 'suv' ? 1.95 : 1.4), car.z + hz * 0.4);
      cam.look.set(car.x + hx * 30, car.y + 1.0, car.z + hz * 30);
      camera.lookAt(cam.look); setFov(70 + sp * 0.12 + (car.nitroOn ? 6 : 0)); return;
    }
    dist = (cam.mode === 0 ? 6.6 : 10) + sp * 0.025; hgt = cam.mode === 0 ? 2.35 : 3.6; ahead = 5;
    const tx = car.x - fx * dist, tz = car.z - fz * dist;
    let ty = car.y + hgt;
    ty = Math.max(ty, height(tx, tz) + 1.2);
    if (snap) cam.pos.set(tx, ty, tz); else cam.pos.lerp(new THREE.Vector3(tx, ty, tz), Math.min(1, dt * 9));
    camera.position.copy(cam.pos);
    if (cam.shake > 0) { camera.position.x += (Math.random() - 0.5) * cam.shake; camera.position.y += (Math.random() - 0.5) * cam.shake; cam.shake = Math.max(0, cam.shake - dt * 1.5); }
    cam.look.set(car.x + fx * ahead, car.y + 1.15, car.z + fz * ahead);
    camera.lookAt(cam.look);
    setFov(58 + sp * 0.13 + (car.nitroOn ? 7 : 0));
  }

  // ---------- minimap ----------
  const mapC = $('map'), mg = mapC.getContext('2d');
  let mapScale = 1, mapPath = null;
  let minX = Infinity, maxX = -Infinity, minZ = Infinity, maxZ = -Infinity;
  for (let i = 0; i < T.N; i++) { minX = Math.min(minX, T.x[i]); maxX = Math.max(maxX, T.x[i]); minZ = Math.min(minZ, T.z[i]); maxZ = Math.max(maxZ, T.z[i]); }
  function sizeMap() {
    const r = mapC.getBoundingClientRect(), d = Math.min(2, dpr);
    mapC.width = Math.max(10, r.width * d); mapC.height = Math.max(10, r.height * d);
    const pad = 10 * d;
    mapScale = Math.min((mapC.width - pad * 2) / (maxX - minX), (mapC.height - pad * 2) / (maxZ - minZ));
    // north up: +z up on screen, +x (sea) on the right
    const mx = x => mapC.width - pad - (maxX - x) * mapScale - ((mapC.width - pad * 2) - (maxX - minX) * mapScale) / 2;
    const mz = z => pad + (maxZ - z) * mapScale + ((mapC.height - pad * 2) - (maxZ - minZ) * mapScale) / 2;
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
    if (race.state === 'race' && p.wrongWay > 1.2 && msgT <= 0.1) flash('WRONG WAY<small>Tap RESET or turn round</small>', 0.4, true);
  }

  // ---------- game state ----------
  const world = {};
  const game = { mode: 'menu', race: null, meshes: [], last: 0, acc: 0, fpsT: 0, fpsN: 0, frameMs: 16, qT: 0 };

  function newRace() {
    game.meshes.forEach(m => scene.remove(m.root));
    game.race = S.createRace({ laps: save.laps, player: save.car, difficulty: save.diff, seed: (Math.random() * 1e9) | 0 });
    game.meshes = game.race.cars.map(c => makeCarMesh(c.spec));
    game.race.cars.forEach((c, k) => updateCarMesh(c, game.meshes[k]));
    $('carname').textContent = game.race.player.spec.name + ' · ' + game.race.player.spec.cls;
  }

  function resetPlayer() {
    const r = game.race; if (!r || game.mode !== 'race' || r.state !== 'race') return;
    const p = r.player; if (p.resetCool > 0) return;
    const d = p.dist; const s = p.s, lat = clamp(p.lat, -4, 4);
    const pt = S.pointAt(s, lat);
    p.x = pt.x; p.z = pt.z; p.h = pt.head; p.vx = p.vz = p.vF = p.vL = 0; p.steerS = 0; p.dist = d; p.wrongWay = 0; p.resetCool = 1.5;
    updateCamera(p, 0, true);
  }

  function showMenu() {
    game.mode = 'menu';
    $('menu').classList.remove('hidden'); $('hud').classList.add('hidden'); $('pad').classList.add('hidden');
    $('pause').classList.add('hidden'); $('results').classList.add('hidden');
    newRace(); renderMenu();
  }
  function startRace() {
    initAudio();
    if (isTouch) { const el = document.documentElement; try { const p = el.requestFullscreen && el.requestFullscreen({ navigationUI: 'hide' }); p && p.then(() => screen.orientation && screen.orientation.lock && screen.orientation.lock('landscape').catch(() => {})).catch(() => {}); } catch (e) {} }
    $('menu').classList.add('hidden'); $('results').classList.add('hidden'); $('pause').classList.add('hidden');
    $('hud').classList.remove('hidden'); $('pad').classList.remove('hidden'); $('pad').classList.toggle('auto', !isTouch);
    newRace();
    game.mode = 'race'; S.startCountdown(game.race);
    cam.mode = cam.mode || 0; updateCamera(game.race.player, 0, true);
    flash('3', 1); beep(520, 0.18);
    lastBeep = 3;
  }
  let lastBeep = 3;
  function pause() { if (game.mode !== 'race') return; game.mode = 'paused'; $('pause').classList.remove('hidden'); if (audio.eg) audio.eg.gain.value = 0; }
  function resume() { if (game.mode !== 'paused') return; $('pause').classList.add('hidden'); game.mode = 'race'; game.last = performance.now(); }

  function finishScreen() {
    const r = game.race, p = r.player;
    game.mode = 'results';
    const order = r.cars.slice().sort((a, b) => S.projectedTime(r, a) - S.projectedTime(r, b));
    // keep the player's real place
    const key = save.car + '|' + r.laps;
    const rec = save.best[key] || {}; let newLap = false, newRace = false;
    if (p.bestLap && (!rec.lap || p.bestLap < rec.lap)) { rec.lap = p.bestLap; newLap = true; }
    if (!rec.race || p.finishTime < rec.race) { rec.race = p.finishTime; newRace = true; }
    save.best[key] = rec; const tb = save.best.track || {}; if (p.bestLap && (!tb.lap || p.bestLap < tb.lap)) { tb.lap = p.bestLap; tb.car = p.spec.name; } save.best.track = tb; persist();
    const place = order.indexOf(p) + 1;
    const ord = ['1st', '2nd', '3rd', '4th', '5th', '6th'][place - 1];
    $('resTitle').textContent = place === 1 ? 'You win!' : 'Finished ' + ord;
    $('resBig').innerHTML = `<div><b>${ord}</b><span>Place</span></div><div><b>${fmt3(p.finishTime)}</b><span>Race time${newRace ? ' · <span class="new">record</span>' : ''}</span></div><div><b>${fmt3(p.bestLap)}</b><span>Best lap${newLap ? ' · <span class="new">record</span>' : ''}</span></div>`;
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
  function renderMenu() {
    $('cars').innerHTML = S.PLAYABLE.map(id => {
      const c = S.CARS.find(x => x.id === id), st = STATS[id];
      return `<button class="car" data-car="${id}" aria-pressed="${save.car === id}"><span class="sw" style="background:${c.paint}"></span><strong>${c.name}</strong><small>${c.cls}</small>` +
        ['Speed', 'Accel', 'Grip'].map((n, k) => `<span class="stat">${n}<i style="--v:${st[k] * 100}%"></i></span>`).join('') + '</button>';
    }).join('');
    $('blurb').textContent = S.CARS.find(c => c.id === save.car).blurb;
    const chips = (row, label, opts, cur, key) => { $(row).innerHTML = `<span>${label}</span>` + opts.map(([v, t]) => `<button class="chip" data-${key}="${v}" aria-pressed="${cur == v}">${t}</button>`).join(''); };
    chips('lapsRow', 'Laps', [[1, '1'], [3, '3'], [5, '5']], save.laps, 'laps');
    chips('diffRow', 'Rivals', [['easy', 'Easy'], ['normal', 'Normal'], ['hard', 'Hard']], save.diff, 'diff');
    renderOpts();
    const rec = save.best[save.car + '|' + save.laps], tb = save.best.track;
    $('bestline').textContent = (rec && rec.race ? `Your best ${save.laps}-lap race in this car: ${fmt3(rec.race)}. ` : '') + (tb && tb.lap ? `Track best lap: ${fmt3(tb.lap)} (${tb.car}).` : 'No lap record yet.');
  }
  function renderOpts() {
    $('optRow').innerHTML = `<span>Options</span><button class="chip" data-opt="autoGas" aria-pressed="${save.autoGas}">Auto gas</button><button class="chip" data-opt="sound" aria-pressed="${save.sound}">Sound</button>`;
  }
  $('menu').addEventListener('click', e => {
    const b = e.target.closest('button'); if (!b) return;
    initAudio();
    if (b.dataset.car) { save.car = b.dataset.car; persist(); newRace(); renderMenu(); beep(700, 0.05, 0.12); }
    else if (b.dataset.laps) { save.laps = +b.dataset.laps; persist(); renderMenu(); }
    else if (b.dataset.diff) { save.diff = b.dataset.diff; persist(); renderMenu(); }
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
  // wall hits come from the sim directly
  const origStep = null;

  // ---------- loop ----------
  const DT = 1 / 120;
  function frame(now) {
    requestAnimationFrame(frame);
    const dtReal = Math.min(0.1, (now - (game.last || now)) / 1000); game.last = now;
    const r = game.race;
    if (!r) return;
    const p = r.player;
    if (game.mode === 'race') {
      readInput(p);
      if (r.state === 'countdown' || r.state === 'race' || r.state === 'finished') {
        if (r.state === 'finished') { p.input.steer = 0; }
        game.acc += dtReal;
        let n = 0;
        while (game.acc >= DT && n < 12) {
          if (p.finished) { p.ai = true; }
          const hitBefore = p.hitWall;
          S.updateRace(r, DT); game.acc -= DT; n++;
          if (p.hitWall > hitBefore + 0.05) { thump(p.hitWall); cam.shake = Math.min(0.6, p.hitWall); }
        }
        if (p.resetCool > 0) p.resetCool -= dtReal;
        handleEvents(r);
        if (game.finishAt && now > game.finishAt) { game.finishAt = 0; finishScreen(); }
      }
      updateCamera(p, dtReal, false);
      updateHUD(r, dtReal);
      if ((game.fpsN & 3) === 0) drawMap(r);
    } else if (game.mode === 'menu') {
      cam.orbit += dtReal * 0.18;
      const a = cam.orbit, d = 9;
      camera.position.set(p.x + Math.sin(a) * d, p.y + 2.4, p.z + Math.cos(a) * d);
      camera.lookAt(p.x, p.y + 0.8, p.z);
      setFov(50);
    } else if (game.mode === 'results') {
      // keep the cars rolling behind the results
      game.acc += dtReal; let n = 0;
      while (game.acc >= DT && n < 12) { S.updateRace(r, DT); game.acc -= DT; n++; }
      r.events.length = 0;
      cam.orbit += dtReal * 0.25;
      camera.position.set(p.x + Math.sin(cam.orbit) * 10, p.y + 3, p.z + Math.cos(cam.orbit) * 10);
      camera.lookAt(p.x, p.y + 0.8, p.z);
    }
    // visuals
    r.cars.forEach((c, k) => {
      updateCarMesh(c, game.meshes[k]);
      if (game.mode === 'menu' || game.mode === 'paused') return;
      const near = c === p || Math.hypot(c.x - camera.position.x, c.z - camera.position.z) < 60;
      if (!near) return;
      const hx = Math.sin(c.h), hz = Math.cos(c.h);
      if ((c.drifting && Math.abs(c.vL) > 2.5) || (c.slip > 0.6 && Math.abs(c.vF) > 10)) { if (Math.random() < 0.5) for (const sd of [-0.8, 0.8]) puff(c.x - hx * 1.4 + hz * -sd, c.y, c.z - hz * 1.4 + hx * sd, 0xeeeeee, 1.2); }
      else if (c.offroad && Math.abs(c.vF) > 8 && Math.random() < 0.35) puff(c.x - hx * 1.8, c.y, c.z - hz * 1.8, 0xb9a77c, 1.4);
    });
    updateSmoke(game.mode === 'paused' ? 0 : dtReal);
    if (world.boats) for (const b of world.boats) { b.position.y = 0.2 + Math.sin(now / 900 + b.userData.ph) * 0.15; b.rotation.z = Math.sin(now / 1100 + b.userData.ph) * 0.05; }
    world.sky.position.copy(camera.position);
    if (game.mode !== 'paused') updateAudio(p, dtReal, game.mode === 'race' && r.state !== 'grid');
    renderer.render(scene, camera);

    // frame rate and automatic quality
    game.fpsN++; game.fpsT += dtReal; game.frameMs = lerp(game.frameMs, dtReal * 1000, 0.05);
    if (game.fpsT > 1) {
      const fps = game.fpsN / game.fpsT; game.fpsN = 0; game.fpsT = 0;
      $('fps').textContent = Math.round(fps) + ' FPS · ' + pixelRatio.toFixed(2) + 'x';
      game.qT++;
      if (game.qT > 2 && game.mode === 'race') {
        if (fps < 42 && pixelRatio > 0.6) { pixelRatio = Math.max(0.6, pixelRatio - 0.15); renderer.setPixelRatio(pixelRatio); resize(); game.qT = 0; }
        else if (fps > 58 && pixelRatio < Math.min(dpr, isTouch ? 1.5 : 2) - 0.05 && game.qT > 6) { pixelRatio = Math.min(pixelRatio + 0.1, Math.min(dpr, 2)); renderer.setPixelRatio(pixelRatio); resize(); game.qT = 0; }
      }
    }
  }

  // ---------- boot ----------
  window.addEventListener('resize', resize);
  window.addEventListener('orientationchange', () => setTimeout(resize, 200));
  setTimeout(() => {
    try {
      buildWorld();
      resize();
      showMenu();
      $('load').classList.add('hidden');
      $('soundBtn').textContent = 'Sound: ' + (save.sound ? 'on' : 'off');
      requestAnimationFrame(frame);
    } catch (err) {
      $('loadmsg').textContent = 'Could not start the game: ' + err.message;
      console.error(err);
    }
  }, 30);

  // test hook
  window.__apex = { game, S, camera, renderer, scene };
})();
