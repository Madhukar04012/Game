const S = require('../sim.js');
const T = S.track;
console.log('track length', T.length.toFixed(0), 'm, samples', T.N, 'y range', Math.min(...T.y).toFixed(1), Math.max(...T.y).toFixed(1));
let maxK = 0; for (let i = 0; i < T.N; i++) maxK = Math.max(maxK, Math.abs(T.curv[i]));
console.log('tightest bend radius', (1 / maxK).toFixed(0), 'm');
// self-intersection / closeness check: non-neighbour samples closer than 40 m
let close = 0;
for (let i = 0; i < T.N; i += 3) for (let j = 0; j < T.N; j += 3) {
  const di = Math.min(Math.abs(i - j), T.N - Math.abs(i - j));
  if (di * T.step > 120 && Math.hypot(T.x[i] - T.x[j], T.z[i] - T.z[j]) < 45) close++;
}
console.log('track parts closer than 45 m to each other:', close);
let seaHits = 0; for (let i = 0; i < T.N; i++) if (T.x[i] + 15 > S.coastX(T.z[i])) seaHits++;
console.log('samples near/in sea:', seaHits);

for (const diff of ['easy', 'normal', 'hard']) for (const pl of S.PLAYABLE) {
  const race = S.createRace({ laps: 3, player: pl, difficulty: diff, allAI: true });
  S.startCountdown(race);
  const dt = 1 / 120; let t = 0, walls = 0, offroad = 0;
  race.cars.forEach(c => c._w = 0);
  while (t < 600) {
    S.updateRace(race, dt); t += dt;
    for (const c of race.cars) { if (c.hitWall > 0.9) c._w++; if (c.offroad) offroad++; }
    if (race.cars.every(c => c.finished)) break;
    race.events.length = 0;
  }
  const res = race.cars.slice().sort((a, b) => (a.finishTime || 1e9) - (b.finishTime || 1e9));
  console.log(diff, pl, 'finished', race.cars.filter(c => c.finished).length + '/6 in', t.toFixed(0) + 's', '| order', res.map(c => c.spec.name.split(' ')[0] + ' ' + (c.finishTime ? c.finishTime.toFixed(1) : 'DNF') + ' best ' + c.bestLap.toFixed(1)).join(', '), '| offroad frac', (offroad / (t * 120 * 6)).toFixed(3));
}
// top speed on a straight for each car: free run with throttle, no steer
for (const spec of S.CARS) {
  const race = S.createRace({ player: spec.id }); const c = race.player;
  race.state = 'race';
  let t = 0, t100 = 0;
  while (t < 30) { c.input.throttle = 1; c.input.steer = 0; S.stepCar(c, 1 / 120); { const p = S.pointAt(500, 0); c.x = p.x; c.z = p.z; c.h = p.head; c.idx = -1; c.s = 500; c.dist = 500; } t += 1 / 120; if (!t100 && c.vF * 3.6 >= 100) t100 = t; }
  console.log(spec.name, '0-100', t100.toFixed(1) + 's', 'top', (c.vF * 3.6).toFixed(0), 'km/h');
}
