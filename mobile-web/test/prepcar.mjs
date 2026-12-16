import { NodeIO } from '@gltf-transform/core';
import { ALL_EXTENSIONS, KHRMaterialsVariants, KHRMaterialsTransmission, KHRMaterialsIridescence, EXTMeshoptCompression } from '@gltf-transform/extensions';
import { prune, dedup, weld, resample, textureCompress, simplify, meshopt, reorder, quantize } from '@gltf-transform/functions';
import { MeshoptEncoder, MeshoptSimplifier } from 'meshoptimizer';
import sharp from 'sharp';
await MeshoptEncoder.ready; await MeshoptSimplifier.ready;
const io = new NodeIO().registerExtensions(ALL_EXTENSIONS).registerDependencies({ 'meshopt.encoder': MeshoptEncoder });
const lod = process.argv[3] === 'lod';
// Usage: node prepcar.mjs <out.glb> [lod] <CarConcept.glb from glTF-Sample-Assets>
const doc = await io.read(process.argv[4] || 'CarConcept.glb');
const root = doc.getRoot();
// 1. remove logo-bearing nodes
for (const n of root.listNodes()) {
  const nm = n.getName();
  if (nm === 'License Plate' || nm === 'InteriorSteeringEmblem') n.dispose();
  if (lod && /^Interior/.test(nm)) n.dispose();
}
// 2. drop logo atlas used as emissive
for (const m of root.listMaterials()) {
  const e = m.getEmissiveTexture();
  if (e && e.getSize()[0] === 512 && e.getSize()[1] === 128) { m.setEmissiveTexture(null); m.setEmissiveFactor([0,0,0]); }
  if (m.getName() === 'Glass') {
    m.setExtension('KHR_materials_transmission', null);
    m.setAlphaMode('BLEND'); m.setBaseColorFactor([0.04,0.05,0.06,0.45]); m.setRoughnessFactor(0.02); m.setMetallicFactor(0);
  }
}
// 3. remove material variants (keep default paints)
const vExt = doc.getRoot().listExtensionsUsed().find(e => e.extensionName === 'KHR_materials_variants');
if (vExt) vExt.dispose();
// 4. paint over tyre-side logos in base colour and normal maps
async function patch(tex, fill) {
  const img = tex.getImage();
  const { width, height } = await sharp(img).metadata();
  const sx = width / 1024, sy = height / 1024;
  const rects = [[0,345,100,300],[935,420,89,190]].map(([x,y,w,h]) => ({ input: { create: { width: Math.round(w*sx), height: Math.round(h*sy), channels: 3, background: fill } }, left: Math.round(x*sx), top: Math.round(y*sy) }));
  tex.setImage(await sharp(img).composite(rects).png().toBuffer()); tex.setMimeType('image/png');
}
const tire = root.listMaterials().find(m => m.getName() === 'Tireside');
if (tire) {
  if (tire.getBaseColorTexture()) await patch(tire.getBaseColorTexture(), { r: 30, g: 30, b: 30 });
  if (tire.getNormalTexture()) await patch(tire.getNormalTexture(), { r: 128, g: 128, b: 255 });
}
await doc.transform(
  prune(), dedup(), weld(),
  ...(lod ? [simplify({ simplifier: MeshoptSimplifier, ratio: 0.2, error: 0.002 })] : []),
  textureCompress({ encoder: sharp, targetFormat: 'webp', resize: lod ? [256, 256] : [1024, 1024], quality: 88 }),
  prune(),
  meshopt({ encoder: MeshoptEncoder, level: 'medium' })
);
let tris = 0; for (const me of root.listMeshes()) for (const p of me.listPrimitives()) tris += (p.getIndices() ? p.getIndices().getCount() : p.getAttribute('POSITION').getCount()) / 3;
await io.write(process.argv[2], doc);
console.log('wrote', process.argv[2], 'tris', tris, 'materials', root.listMaterials().map(m=>m.getName()).join('|'), 'textures', root.listTextures().length);
