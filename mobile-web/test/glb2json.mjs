// Wraps a .glb car model as base64 in a .json file: the game page's host serves .json but not .glb,
// and blocks data: and blob: URLs, so cars.js decodes these bytes in memory.
// Usage: node glb2json.mjs car.glb ../assets/car.json
import fs from 'fs';
const [src, dst] = process.argv.slice(2);
const b = fs.readFileSync(src);
fs.writeFileSync(dst, JSON.stringify({ format: 'glb-base64', model: 'Car Concept by Eric Chadwick, CC BY 4.0 (see README)', glb: b.toString('base64') }));
console.log(dst, fs.statSync(dst).size);
