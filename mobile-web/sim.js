// Apex Coast Mobile: game simulation (track, cars, AI, race). No DOM, no rendering.
// Runs in the browser (window.ApexSim) and in Node for tests (module.exports).
(function (root) {
  'use strict';

  // ---------- helpers ----------
  const clamp = (v, a, b) => (v < a ? a : v > b ? b : v);
  const lerp = (a, b, t) => a + (b - a) * t;
  const smooth = (a, b, x) => { const t = clamp((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t); };
  const wrapAngle = a => { while (a > Math.PI) a -= 2 * Math.PI; while (a < -Math.PI) a += 2 * Math.PI; return a; };
  function rng(seed) { let s = seed >>> 0; return () => { s = (s + 0x6D2B79F5) >>> 0; let t = s; t = Math.imul(t ^ (t >>> 15), t | 1); t ^= t + Math.imul(t ^ (t >>> 7), t | 61); return ((t ^ (t >>> 14)) >>> 0) / 4294967296; }; }

  // ---------- world shape ----------
  // The sea lies east (+x). Land rises into hills to the west.
  function coastX(z) { return 95 + 40 * Math.sin(z / 150) + 18 * Math.sin(z / 53 + 1.3); }
  function rawHeight(x, z) {
    const sea = x - coastX(z);
    let h;
    if (sea > 0) h = -Math.min(sea * 0.12, 9);
    else {
      const inland = -sea;
      h = Math.min(inland * 0.05, 1.6);
      const hills = smooth(60, 420, inland);
      h += hills * (9 + 7 * Math.sin(x / 170 + 0.4) * Math.cos(z / 130) + 4 * Math.sin(z / 61 + x / 90));
    }
    // a volcanic island out in the bay
    const di = Math.hypot(x - 560, z - 120);
    if (di < 330) h = Math.max(h, 75 * Math.pow(1 - di / 330, 1.25) - 4 - (di < 40 ? (40 - di) * 0.5 : 0));
    return h;
  }

  // ---------- track ----------
  const ROAD_HALF = 7;      // road is 14 m wide
  const WALL = ROAD_HALF + 8; // barrier distance from the centre line
  const CTRL = [
    [0, -470], [22, -300], [8, -120], [32, 60], [14, 250], [-28, 380], [-120, 455], [-230, 440],
    [-300, 360], [-285, 250], [-330, 150], [-420, 95], [-480, -10], [-455, -140], [-380, -230],
    [-300, -260], [-235, -350], [-170, -470], [-90, -560], [-25, -560]
  ];

  function catmull(p0, p1, p2, p3, t) {
    const t2 = t * t, t3 = t2 * t;
    return 0.5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t2 + (-p0 + 3 * p1 - 3 * p2 + p3) * t3);
  }

  function buildTrack() {
    const n = CTRL.length, dense = [];
    for (let i = 0; i < n; i++) {
      const p0 = CTRL[(i - 1 + n) % n], p1 = CTRL[i], p2 = CTRL[(i + 1) % n], p3 = CTRL[(i + 2) % n];
      for (let k = 0; k < 60; k++) {
        const t = k / 60;
        dense.push([catmull(p0[0], p1[0], p2[0], p3[0], t), catmull(p0[1], p1[1], p2[1], p3[1], t)]);
      }
    }
    // resample at an even 2 m spacing
    const cum = [0];
    for (let i = 1; i <= dense.length; i++) {
      const a = dense[i - 1], b = dense[i % dense.length];
      cum.push(cum[i - 1] + Math.hypot(b[0] - a[0], b[1] - a[1]));
    }
    const total = cum[dense.length];
    const N = Math.round(total / 2), step = total / N;
    const x = new Float32Array(N), z = new Float32Array(N), y = new Float32Array(N);
    let j = 0;
    for (let i = 0; i < N; i++) {
      const d = i * step;
      while (cum[j + 1] < d) j++;
      const a = dense[j], b = dense[(j + 1) % dense.length];
      const t = (d - cum[j]) / (cum[j + 1] - cum[j]);
      x[i] = lerp(a[0], b[0], t); z[i] = lerp(a[1], b[1], t);
    }
    // tangent, heading
    const tx = new Float32Array(N), tz = new Float32Array(N), head = new Float32Array(N), curv = new Float32Array(N);
    for (let i = 0; i < N; i++) {
      const a = (i - 1 + N) % N, b = (i + 1) % N;
      const dx = x[b] - x[a], dz = z[b] - z[a], l = Math.hypot(dx, dz);
      tx[i] = dx / l; tz[i] = dz / l; head[i] = Math.atan2(tx[i], tz[i]);
    }
    for (let i = 0; i < N; i++) {
      const a = (i - 3 + N) % N, b = (i + 3) % N;
      curv[i] = wrapAngle(head[b] - head[a]) / (6 * step); // rad per metre (+ = turning left as heading grows)
    }
    // elevation: terrain under the road, smoothed heavily so the road flows
    const raw = new Float32Array(N);
    for (let i = 0; i < N; i++) raw[i] = rawHeight(x[i], z[i]);
    const W = 45;
    for (let i = 0; i < N; i++) {
      let s = 0;
      for (let k = -W; k <= W; k++) s += raw[(i + k + N) % N];
      y[i] = Math.max(s / (2 * W + 1), 1.2);
    }
    // smoothed curvature for the AI and kerbs
    const curvS = new Float32Array(N);
    for (let i = 0; i < N; i++) { let s = 0; for (let k = -4; k <= 4; k++) s += curv[(i + k + N) % N]; curvS[i] = s / 9; }
    return { N, step, length: total, x, z, y, tx, tz, head, curv: curvS, roadHalf: ROAD_HALF, wall: WALL };
  }

  const track = buildTrack();

  // Nearest centre-line sample, searching near a hint index.
  function locate(px, pz, hint, win) {
    const T = track, N = T.N;
    let best = -1, bd = Infinity;
    if (hint == null || hint < 0) {
      for (let i = 0; i < N; i++) { const d = (T.x[i] - px) ** 2 + (T.z[i] - pz) ** 2; if (d < bd) { bd = d; best = i; } }
    } else {
      win = win || 40;
      for (let k = -win; k <= win; k++) {
        const i = (hint + k + N) % N;
        const d = (T.x[i] - px) ** 2 + (T.z[i] - pz) ** 2;
        if (d < bd) { bd = d; best = i; }
      }
    }
    const i = best;
    const dx = px - T.x[i], dz = pz - T.z[i];
    const along = dx * T.tx[i] + dz * T.tz[i];
    // right vector of the road (see car frame notes below): (-tz, tx)
    const lat = dx * -T.tz[i] + dz * T.tx[i];
    let s = i * T.step + along; if (s < 0) s += T.length; if (s >= T.length) s -= T.length;
    return { i, s, lat };
  }

  function trackY(i, lat) {
    const T = track, N = T.N;
    return T.y[i];
  }

  // Ground height anywhere, blending the road level into the natural land.
  function groundHeight(x, z, hint) {
    const L = locate(x, z, hint, hint == null ? 0 : 60);
    const d = Math.abs(L.lat);
    const w = smooth(ROAD_HALF + 4, ROAD_HALF + 42, d);
    return lerp(track.y[L.i] - 0.12, Math.max(rawHeight(x, z), track.y[L.i] - 14), w);
  }

  // Point on the centre line at distance s, with a sideways offset.
  function pointAt(s, lat) {
    const T = track;
    s = ((s % T.length) + T.length) % T.length;
    const f = s / T.step, i = Math.floor(f) % T.N, j = (i + 1) % T.N, t = f - Math.floor(f);
    const x = lerp(T.x[i], T.x[j], t), z = lerp(T.z[i], T.z[j], t);
    const tx = T.tx[i], tz = T.tz[i];
    lat = lat || 0;
    return { x: x - tz * lat, z: z + tx * lat, y: lerp(T.y[i], T.y[j], t), head: Math.atan2(tx, tz), i };
  }

  // ---------- cars ----------
  // Heading h: forward = (sin h, cos h) in x/z. Right (as seen from behind) = (-cos h, sin h).
  // Steering right lowers h.
  const CARS = [
    { id: 'vexa', name: 'Vexa GT', cls: 'A Super', body: 'coupe', paint: '#c8121f', top: 73, accel: 11.5, grip: 7.5, steer: 1.85, offroad: 0.55, blurb: 'Front-mid V8 grand tourer. Balanced and easy to place.' },
    { id: 'orin', name: 'Orin Stradale', cls: 'A Super', body: 'mid', paint: '#ff6a00', top: 76, accel: 12.6, grip: 6.6, steer: 2.0, offroad: 0.5, blurb: 'Mid V8 supercar. Fastest, but it slides easily.' },
    { id: 'taiga', name: 'Taiga Trekker', cls: 'B Off-road', body: 'suv', paint: '#2f5b3a', top: 63, accel: 10.2, grip: 8.6, steer: 1.7, offroad: 0.85, blurb: 'Boxy 4x4. Slower, but grippy and happy on the grass.' },
    { id: 'hikari', name: 'Hikari GT-S', cls: 'C Sport', body: 'coupe', paint: '#1f5fd1', top: 70, accel: 11.2, grip: 7.2, steer: 1.85, offroad: 0.55 },
    { id: 'skua', name: 'Skua V10', cls: 'A Super', body: 'mid', paint: '#f2c014', top: 74, accel: 12.0, grip: 7.0, steer: 1.95, offroad: 0.5 },
    { id: 'bronte', name: 'Bronte 24', cls: 'B Muscle', body: 'coupe', paint: '#16181c', top: 72, accel: 11.8, grip: 6.8, steer: 1.75, offroad: 0.55 }
  ];
  const PLAYABLE = ['vexa', 'orin', 'taiga'];

  function makeCar(spec, ai) {
    return {
      spec, ai: !!ai, x: 0, z: 0, y: 0, h: 0, vx: 0, vz: 0, vF: 0, vL: 0, yaw: 0, steerS: 0,
      idx: -1, s: 0, lat: 0, dist: 0, lap: 1, lapStart: 0, lastLap: 0, bestLap: 0, finished: false, finishTime: 0,
      nitro: 0.35, nitroOn: false, drifting: false, slip: 0, offroad: false, braking: false,
      wheelSpin: 0, pitch: 0, roll: 0, stuck: 0, wrongWay: 0, hitWall: 0, place: 1,
      input: { steer: 0, throttle: 0, brake: 0, drift: false, nitro: false },
      aiSkill: 1, aiLine: 0, aiNitroT: 0, laps: []
    };
  }

  function placeCar(car, s, lat) {
    const p = pointAt(s, lat);
    car.x = p.x; car.z = p.z; car.h = p.head; car.vx = car.vz = 0; car.vF = car.vL = 0; car.yaw = 0;
    const L = locate(car.x, car.z, null);
    car.idx = L.i; car.s = L.s; car.lat = L.lat;
    car.y = track.y[L.i];
  }

  // One physics step.
  function stepCar(car, dt, world) {
    const sp = car.spec, inp = car.input, diff = car.ai ? car.aiSkill * (car.rubber || 1) : 1;
    const fx = Math.sin(car.h), fz = Math.cos(car.h), rx = -fz, rz = fx;
    let vF = car.vx * fx + car.vz * fz, vL = car.vx * rx + car.vz * rz;

    car.offroad = Math.abs(car.lat) > ROAD_HALF + 0.8;
    let vmax = sp.top * diff, acc = sp.accel * diff;
    if (car.offroad) vmax *= sp.offroad;

    car.nitroOn = inp.nitro && car.nitro > 0.02 && inp.throttle > 0.1 && !car.offroad;
    if (car.nitroOn) { vmax *= 1.17; acc += 7; car.nitro = Math.max(0, car.nitro - 0.32 * dt); }
    else car.nitro = Math.min(1, car.nitro + 0.012 * dt);

    // engine and brakes
    if (inp.throttle > 0 && vF > -1) {
      const f = clamp(vF / vmax, 0, 1.2);
      vF += acc * inp.throttle * (1 - Math.pow(Math.min(f, 1), 1.7)) * dt;
      if (f > 1) vF -= (vF - vmax) * 1.5 * dt;
    }
    car.braking = false;
    if (inp.brake > 0) {
      if (vF > 0.8) { vF -= 24 * inp.brake * dt; car.braking = true; }
      else vF = Math.max(-11, vF - 6 * inp.brake * dt);
    }
    // drag and rolling resistance
    vF -= Math.sign(vF) * (0.35 + 0.00035 * vF * vF + (inp.throttle > 0 ? 0 : 0.9)) * dt;
    if (car.offroad) vF -= vF * 0.6 * dt;
    if (Math.abs(vF) < 0.05 && inp.throttle === 0 && inp.brake === 0) vF = 0;

    // steering
    car.steerS += clamp(inp.steer - car.steerS, -6 * dt, 6 * dt);
    const as = Math.abs(vF);
    const spdF = clamp(as / 10, 0, 1) * (1 - 0.42 * clamp((as - 22) / 50, 0, 1));
    car.drifting = inp.drift && as > 14;
    let yaw = -car.steerS * sp.steer * spdF * Math.sign(vF || 1);
    if (car.drifting) yaw *= 1.38;
    car.yaw = yaw;
    car.h += yaw * dt;

    // lateral grip (re-read velocity in the turned frame)
    const fx2 = Math.sin(car.h), fz2 = Math.cos(car.h), rx2 = -fz2, rz2 = fx2;
    const vx0 = fx * vF + rx * vL, vz0 = fz * vF + rz * vL;
    vF = vx0 * fx2 + vz0 * fz2; vL = vx0 * rx2 + vz0 * rz2;
    let g = sp.grip * (car.offroad ? 0.75 : 1);
    if (car.drifting) { g *= 0.22; vF -= 1.6 * dt * Math.sign(vF); }
    if (inp.brake > 0.5 && as > 20) g *= 0.85;
    const keep = Math.exp(-g * dt);
    const removed = vL * (1 - keep);
    vL *= keep;
    // part of the sideways speed turns back into forward speed (tyres bite)
    if (vF > 0) vF = Math.min(vmax * 1.05, vF + Math.abs(removed) * (car.drifting ? 0.25 : 0.55));
    car.slip = clamp(Math.abs(vL) / 6, 0, 1);

    // drifting charges nitro
    if (car.drifting && Math.abs(vL) > 2.5 && !car.offroad) car.nitro = Math.min(1, car.nitro + 0.22 * dt);

    car.vF = vF; car.vL = vL;
    car.vx = fx2 * vF + rx2 * vL; car.vz = fz2 * vF + rz2 * vL;
    car.x += car.vx * dt; car.z += car.vz * dt;

    // track position
    const L = locate(car.x, car.z, car.idx);
    let ds = L.s - car.s;
    if (ds > track.length / 2) ds -= track.length; else if (ds < -track.length / 2) ds += track.length;
    car.dist += ds; car.s = L.s; car.idx = L.i; car.lat = L.lat;

    // barriers
    car.hitWall = Math.max(0, car.hitWall - dt);
    if (Math.abs(L.lat) > WALL) {
      const side = Math.sign(L.lat), over = Math.abs(L.lat) - WALL;
      const nx = -track.tz[L.i] * side, nz = track.tx[L.i] * side; // outward normal
      car.x -= nx * over; car.z -= nz * over; car.lat = side * WALL;
      const vn = car.vx * nx + car.vz * nz;
      if (vn > 0) {
        car.vx -= nx * vn * 1.3; car.vz -= nz * vn * 1.3;
        const scrub = clamp(1 - vn * 0.05, 0.55, 0.97);
        car.vx *= scrub; car.vz *= scrub;
        if (vn > 3) car.hitWall = Math.min(1, vn / 20) + 0.01;
        if (world && world.onHit && vn > 3) world.onHit(car, vn);
      }
      const f3 = Math.sin(car.h), z3 = Math.cos(car.h);
      car.vF = car.vx * f3 + car.vz * z3; car.vL = car.vx * -z3 + car.vz * f3;
    }

    car.y = track.y[car.idx] - (car.offroad ? smooth(ROAD_HALF, WALL + 4, Math.abs(car.lat)) * 0.25 : 0);
    // pitch from slope, roll from cornering
    const ahead = (car.idx + 3) % track.N, back = (car.idx - 3 + track.N) % track.N;
    const dirSign = (fx2 * track.tx[car.idx] + fz2 * track.tz[car.idx]) >= 0 ? 1 : -1;
    const slope = (track.y[ahead] - track.y[back]) / (6 * track.step) * dirSign;
    car.pitch = lerp(car.pitch, -Math.atan(slope) + clamp(-(car.braking ? 1 : 0) * 0.03 + (inp.throttle > 0 && as < 30 ? 0.015 : 0), -0.05, 0.05), Math.min(1, 8 * dt));
    car.roll = lerp(car.roll, clamp(-yaw * as * 0.004, -0.09, 0.09), Math.min(1, 6 * dt));
    car.wheelSpin += vF * dt / 0.34;

    // wrong way
    const facing = fx2 * track.tx[car.idx] + fz2 * track.tz[car.idx];
    if (facing < -0.3 && as > 4) car.wrongWay += dt; else car.wrongWay = Math.max(0, car.wrongWay - dt * 2);
  }

  // ---------- AI ----------
  function maxCurvAhead(fromS, span) {
    let k = 0;
    for (let d = 0; d < span; d += 4) {
      const p = pointAt(fromS + d, 0);
      const c = Math.abs(track.curv[p.i]);
      // a bend further away matters less, because there is room to brake
      const eff = c / (1 + d * 0.004);
      if (eff > k) k = eff;
    }
    return k;
  }

  function driveAI(car, dt, race) {
    const inp = car.input, as = Math.abs(car.vF);
    const look = 10 + as * 0.55;
    const s = car.s;
    // racing line: drift to the inside of bends, plus this driver's own lane
    const cAhead = track.curv[pointAt(s + look + 10, 0).i];
    const inside = clamp(cAhead * 160, -1, 1) * -(ROAD_HALF * 0.55);
    let line = clamp(car.aiLine + inside, -ROAD_HALF + 1.5, ROAD_HALF - 1.5);
    // avoid the car in front
    for (const o of race.cars) {
      if (o === car) continue;
      let d = o.s - car.s; if (d < -track.length / 2) d += track.length; if (d > track.length / 2) d -= track.length;
      if (d > 0 && d < 16 && Math.abs(o.lat - line) < 3.2) { line = o.lat > 0 ? o.lat - 4 : o.lat + 4; line = clamp(line, -ROAD_HALF + 1, ROAD_HALF - 1); }
    }
    const tp = pointAt(s + look, line);
    const want = Math.atan2(tp.x - car.x, tp.z - car.z);
    const err = wrapAngle(want - car.h);
    inp.steer = clamp(-err * 2.6 - car.yaw * 0.12, -1, 1);

    const k = maxCurvAhead(s + 5, 40 + as * 1.6);
    const latMax = 15.5 * Math.sqrt(car.spec.grip / 7.5) * car.aiSkill * (car.rubber || 1);
    const vt = k > 1e-4 ? Math.sqrt(latMax / k) : 999;
    if (as > vt + 1.5) { inp.throttle = 0; inp.brake = clamp((as - vt) / 6, 0.3, 1); }
    else if (as > vt - 1) { inp.throttle = 0.4; inp.brake = 0; }
    else { inp.throttle = 1; inp.brake = 0; }
    inp.drift = false;
    // nitro on long straights
        inp.nitro = k < 0.004 && car.nitro > 0.5 && as > 25 ? true : (car.nitroOn && car.nitro > 0.1 && k < 0.006);
    // facing the wrong way (after a spin): turn round on the spot, like a reset
    if (Math.abs(err) > 1.9 && as < 20) car.backT = (car.backT || 0) + dt; else car.backT = 0;
    if (car.backT > 1.2) { const d = car.dist; placeCar(car, car.s, clamp(car.lat, -4, 4)); car.dist = d; car.backT = 0; return; }
    // unstick
    if (race.state === 'race' && !car.finished) {
      if (as < 2) car.stuck += dt; else car.stuck = 0;
      if (car.stuck > 3) { const d = car.dist; placeCar(car, car.s + 6, 0); car.dist = d + 6; car.stuck = 0; }
    }
  }

  // ---------- race ----------
  const DIFF = { easy: [0.74, 0.8], normal: [0.89, 0.94], hard: [0.96, 1.0] };

  function createRace(opts) {
    opts = opts || {};
    const laps = opts.laps || 3, playerId = opts.player || 'vexa', difficulty = opts.difficulty || 'normal';
    const R = rng(opts.seed || 7);
    const pSpec = CARS.find(c => c.id === playerId) || CARS[0];
    const rivals = CARS.filter(c => c.id !== pSpec.id);
    const cars = [];
    const player = makeCar(pSpec, !!opts.allAI);
    // grid: player starts at the back, rivals ahead in pairs
    const order = rivals.concat([pSpec]);
    const dr = DIFF[difficulty] || DIFF.normal;
    order.forEach((spec, k) => {
      const car = spec === pSpec ? player : makeCar(spec, true);
      const row = Math.floor(k / 2), col = k % 2;
      placeCar(car, 18 - row * 9 - col * 3, col ? 3.6 : -3.6);
      car.dist = car.s > track.length / 2 ? car.s - track.length : car.s;
      car.aiLine = (col ? 1 : -1) * (1 + R() * 2.5);
      car.aiSkill = lerp(dr[0], dr[1], spec === pSpec ? 0.5 : R());
      cars.push(car);
    });
    if (opts.allAI) player.aiSkill = 0.95;
    return { cars, player, laps, difficulty, state: 'grid', time: 0, countdown: 3.5, results: null, events: [] };
  }

  function updateRace(race, dt) {
    const ev = race.events;
    if (race.state === 'grid') return;
    if (race.state === 'countdown') {
      const before = Math.ceil(race.countdown);
      race.countdown -= dt;
      const after = Math.ceil(race.countdown);
      if (after !== before && after > 0) ev.push({ t: 'beep', n: after });
      if (race.countdown <= 0) { race.state = 'race'; race.time = 0; ev.push({ t: 'go' }); race.cars.forEach(c => { c.lapStart = 0; }); }
      race.cars.forEach(c => { c.vx = c.vz = c.vF = c.vL = 0; });
      return;
    }
    if (race.state === 'race' || race.state === 'finished') race.time += dt;
    const P = race.player;
    for (const c of race.cars) {
      // gentle catch-up so the pack stays near a human player
      if (c.ai && !P.ai && c !== P) c.rubber = clamp(1 - (c.dist - P.dist) / 2500, 0.93, 1.04);
      if (c.ai || c.finished) {
        if (c.finished) { driveAI(c, dt, race); c.input.throttle = Math.min(c.input.throttle, 0.35); c.input.nitro = false; }
        else driveAI(c, dt, race);
      }
      stepCar(c, dt, race);
      // laps
      if (!c.finished && race.state !== 'grid') {
        while (c.dist >= c.lap * track.length) {
          const lt = race.time - c.lapStart;
          c.lastLap = lt; c.laps.push(lt);
          if (!c.bestLap || lt < c.bestLap) c.bestLap = lt;
          c.lapStart = race.time;
          c.lap++;
          if (c.lap > race.laps) {
            c.finished = true; c.finishTime = race.time;
            ev.push({ t: 'finish', car: c });
            if (c === race.player) { race.state = 'finished'; ev.push({ t: 'playerFinish' }); }
            break;
          } else ev.push({ t: 'lap', car: c, time: lt });
        }
      }
    }
    // car to car contact
    const cs = race.cars;
    for (let i = 0; i < cs.length; i++) for (let j = i + 1; j < cs.length; j++) {
      const a = cs[i], b = cs[j];
      const dx = b.x - a.x, dz = b.z - a.z, d2 = dx * dx + dz * dz;
      if (d2 < 4.2 * 4.2 && d2 > 1e-6) {
        const d = Math.sqrt(d2), nx = dx / d, nz = dz / d, push = (4.2 - d) / 2;
        a.x -= nx * push; a.z -= nz * push; b.x += nx * push; b.z += nz * push;
        const rv = (b.vx - a.vx) * nx + (b.vz - a.vz) * nz;
        if (rv < 0) {
          const imp = -rv * 0.6;
          a.vx -= nx * imp; a.vz -= nz * imp; b.vx += nx * imp; b.vz += nz * imp;
          if (-rv > 2) ev.push({ t: 'bump', a, b, v: -rv });
        }
      }
    }
    // positions
    const ranked = cs.slice().sort((p, q) => {
      if (p.finished && q.finished) return p.finishTime - q.finishTime;
      if (p.finished) return -1; if (q.finished) return 1;
      return q.dist - p.dist;
    });
    ranked.forEach((c, k) => { c.place = k + 1; });
    race.ranked = ranked;
    if (race.state === 'finished' && !race.results) race.results = ranked;
    // everyone done, or long after the player finished
    if (race.state === 'finished') {
      race.afterFinish = (race.afterFinish || 0) + dt;
    }
  }

  function startCountdown(race) { race.state = 'countdown'; race.countdown = 3.5; }

  // Estimated finish time for a car still racing (for the results table).
  function projectedTime(race, c) {
    if (c.finished) return c.finishTime;
    const left = race.laps * track.length - c.dist;
    const avg = c.dist > 50 ? c.dist / Math.max(race.time, 1) : 40;
    return race.time + left / Math.max(avg, 10);
  }

  const api = { track, CARS, PLAYABLE, ROAD_HALF, WALL, coastX, rawHeight, groundHeight, locate, pointAt, createRace, updateRace, startCountdown, stepCar, driveAI, projectedTime, rng, clamp, lerp, smooth, wrapAngle };
  if (typeof module !== 'undefined' && module.exports) module.exports = api; else root.ApexSim = api;
})(typeof window !== 'undefined' ? window : globalThis);
