// Maps the page's import map ("three", "three/addons/...") onto the vendored files in ../lib.
const lib = new URL('../lib/', import.meta.url);
export async function resolve(spec, ctx, next) {
  if (spec === 'three') return { url: new URL('three.module.js', lib).href, shortCircuit: true };
  if (spec.startsWith('three/addons/')) return { url: new URL('addons/' + spec.slice(13), lib).href, shortCircuit: true };
  return next(spec, ctx);
}
