import fs from 'fs';
const [src, dst] = process.argv.slice(2);
const b = fs.readFileSync(src);
let off = 12, json, bin;
while (off < b.length) {
  const len = b.readUInt32LE(off), type = b.readUInt32LE(off + 4);
  const data = b.subarray(off + 8, off + 8 + len);
  if (type === 0x4E4F534A) json = JSON.parse(data.toString('utf8'));
  else if (type === 0x004E4942) bin = data;
  off += 8 + len;
}
json.buffers.forEach((bf, i) => { console.log('buffer', i, JSON.stringify(bf).slice(0, 200)); });
json.buffers[0].uri = 'data:application/octet-stream;base64,' + bin.toString('base64');
fs.writeFileSync(dst, JSON.stringify(json));
console.log(dst, fs.statSync(dst).size);
