"""Builds one showcase car at all five detail levels and writes CarTools/out/<Id>.bin + .json for Unity (CarV2Builder).
Usage: run.ps1 export.py <module>[,<module>]. Only the named cars are touched; the old catalogue generator is never called."""
import sys, importlib, json, os, time, struct
from core import *; import bl, detail
from mathutils import Vector
from mathutils.bvhtree import BVHTree
HERE = os.path.dirname(os.path.abspath(__file__)); OUT = os.path.join(HERE, 'out'); NAMES = list(detail.FIN); GLASSY = ('glass', 'cover', 'smoke', 'rglass')

def rays(n):
    i = np.arange(n)+.5; r = np.sqrt(i/n); a = np.pi*(1+5**.5)*i; return np.stack([r*np.cos(a), r*np.sin(a), np.sqrt(1-r*r)], 1)
def bake_ao(parts, blockers, n=36, reach=.9, ground=True):
    """How open each vertex is to the sky, 0..1. Gives gaps, intakes, arches and the cabin their natural darkness."""
    V = np.concatenate([p['V'] for p in blockers]); o = np.cumsum([0]+[len(p['V']) for p in blockers]); F = np.concatenate([p['F']+k for p, k in zip(blockers, o)]); t = BVHTree.FromPolygons(V.tolist(), F.tolist()); D = rays(n)
    for p in parts:
        A = np.ones(len(p['V']))
        for i, (v, m) in enumerate(zip(p['V'], p['N'])):
            u = np.cross(m, (0, 0, 1.) if abs(m[2]) < .9 else (1., 0, 0)); u /= np.linalg.norm(u); W = D@np.stack([u, np.cross(m, u), m]); s = Vector(v+m*.003); h = 0.
            for d in W:
                r = t.ray_cast(s, Vector(d), reach)
                if r[0] is not None: h += 1-.6*r[3]/reach
                elif ground and d[2] < -.05 and -s.z/d[2] < 1.2: h += .45
            A[i] = 1-h/n
        p['ao'] = np.clip(A, 0, 1)
def uv_of(p):
    """Flat projection in metres along the dominant direction, so carbon weave and mesh keep their real size."""
    V, F, N = p['V'], p['F'], p['N']
    if p.get('uv') is not None: return V, F, N, p['uv'], p['ao']
    k = np.abs(N).argmax(1); ax = np.array([(1, 2), (0, 2), (0, 1)])[k]; i = np.arange(len(V)); return V, F, N, np.stack([V[i, ax[:, 0]], V[i, ax[:, 1]]], 1), p['ao']
def pack(parts, lod, tyre=None):
    """Weld, group into Paint / Detail / Glass, convert axes and write."""
    sub = [[], [], []]; far = {'glass': 'gloss', 'rglass': 'gloss', 'smoke': 'red', 'cover': 'white'}
    for p in parts:
        m = p['mat'] if lod < 2 or p['mat'] not in far else far[p['mat']]; V, F, N, U, A = uv_of(p)
        if m == 'tyre': R0, R1, TW = tyre; r = np.hypot(V[:, 0], V[:, 2]); U = np.stack([np.arctan2(V[:, 2], V[:, 0])/(2*np.pi), np.where(np.abs(N[:, 1]) > .5, np.clip((r-R0)/(R1-R0), 0, 1), 2.5+V[:, 1]/TW)], 1); seam = (U[F][:, :, 0].max(1)-U[F][:, :, 0].min(1)) > .5; V, N, A, U = (np.concatenate([q, q[F[seam]].reshape(-1, *q.shape[1:])]) for q in (V, N, A, U)); F = F.copy(); b = len(V)-3*seam.sum(); F[seam] = b+np.arange(3*seam.sum()).reshape(-1, 3); w = U[b:]; w[w[:, 0] < 0, 0] += 1
        sub[0 if m == 'paint' else 2 if m in GLASSY else 1].append((V, F, N, U, A, NAMES.index(m), p['lamp']))
    R = []; I = []; n = 0
    for g in sub:
        if not g: I.append(np.zeros(0, int)); continue
        o = np.cumsum([0]+[len(x[0]) for x in g]); V, N, U, A = (np.concatenate([x[k] for x in g]) for k in (0, 2, 3, 4)); id_ = np.concatenate([np.full(len(x[0]), x[5]) for x in g]); la = np.concatenate([np.full(len(x[0]), x[6]) for x in g]); F = np.concatenate([x[1]+k for x, k in zip(g, o)])
        a = np.zeros(len(V), np.dtype([('p', '<f4', 3), ('n', '<i2', 4), ('c', 'u1', 4), ('u', '<f2', 2)])); a['p'] = np.stack([-V[:, 1], V[:, 2], V[:, 0]], 1).round(5); N = N/np.maximum(np.linalg.norm(N, axis=1), 1e-9)[:, None]; a['n'][:, :3] = np.round(np.stack([-N[:, 1], N[:, 2], N[:, 0]], 1)*1000)*32.767; a['n'][:, 3] = np.round(A*250)/250*32767; a['u'] = U; a['c'][:, 0] = id_; a['c'][:, 1] = la
        u, inv = np.unique(a.view('V28').ravel(), return_inverse=True); F = inv.ravel()[F]; F = F[(F[:, 0] != F[:, 1]) & (F[:, 1] != F[:, 2]) & (F[:, 2] != F[:, 0])]; R.append(u.tobytes()); I.append((F+n).ravel()); n += len(u)
    return n, b''.join(R), I
def car_parts(car, lod, wheels):
    b = detail.Build(car, lod); car.build(b)
    return detail.fit(detail.slim(b.parts, lod), lod, wheels)
def run(mod):
    car = importlib.import_module(mod); os.makedirs(OUT, exist_ok=True); info = dict(id=car.ID, finishes=NAMES, meshes=[], track=car.TR, front=car.FA, rear=car.RA, radius=car.WR, paint=list(car.PAINT), finish=car.FINISH, sockets=[dict(name=k, x=-v[1], y=v[2], z=v[0]) for k, v in car.SOCKETS.items()]); blob = b''; t = time.time()
    for lod in range(5):
        spin, fix = detail.wheel(lod=lod, **car.WHEEL); parts = car_parts(car, lod, 4*sum(len(p['F']) for p in spin+fix)); bad = [(p['mat'], i) for i, p in enumerate(parts) if not np.isfinite(p['V']).all() or not np.isfinite(p['N']).all()]; assert not bad, bad
        block = [p for p in parts if p['mat'] not in GLASSY and p['mat'] not in ('mirror',)]
        wb = []
        for x in (car.FA, car.RA):
            for k in (1, -1): wb += [dict(V=p['V']*[1, k, 1]+[x, k*car.TR, car.WR], F=p['F'][:, ::k], N=p['N']) for p in spin if p['mat'] in ('tyre', 'steel')]
        n = (40, 28, 20, 16, 12)[lod]; bake_ao(parts, block+wb, n); bake_ao(spin+fix, spin+fix, n, .25, False)
        for name, ps in (('Body', parts), ('Wheel', spin), ('Caliper', fix)):
            if not ps: continue
            c, v, I = pack(ps, lod, (car.WHEEL['Rr'], car.WR, car.TW)); i = np.concatenate(I).astype('<u4').tobytes(); info['meshes'].append(dict(name=name, lod=lod, verts=c, tris=sum(len(q) for q in I)//3, sub=[len(q) for q in I], vo=len(blob), io=len(blob)+len(v))); blob += v+i
        T = {m['name']: m['tris'] for m in info['meshes'] if m['lod'] == lod}; print(car.ID, 'LOD', lod, T, 'car total', T['Body']+4*(T['Wheel']+T.get('Caliper', 0)), round(time.time()-t), 's')
    open(os.path.join(OUT, car.ID+'.bin'), 'wb').write(blob); json.dump(info, open(os.path.join(OUT, car.ID+'.json'), 'w'), indent=1); print(car.ID, round(len(blob)/1e6, 2), 'MB')
def finishes():
    """The finish table as shader constants, so the shader and the generator can never disagree."""
    L = ['// Written by CarTools/export.py from the FIN table in detail.py. Do not edit by hand.', '#ifndef CAR_FINISH', '#define CAR_FINISH', f'#define FIN_COUNT {len(NAMES)}', 'static const half4 FinColor[FIN_COUNT] = { // linear colour, metal'] + ['    half4(%.4g, %.4g, %.4g, %.3g), // %d %s' % (*detail.FIN[n][0], detail.FIN[n][1], i, n) for i, n in enumerate(NAMES)]+['};', 'static const half2 FinSurf[FIN_COUNT] = { // smoothness, pattern']+['    half2(%.3g, %d),' % (detail.FIN[n][2], detail.FIN[n][3]) for n in NAMES]+['};']+[f'#define FIN_{n.upper()} {NAMES.index(n)}' for n in ('caliper', 'cover', 'smoke', 'rglass')]+['#endif', '']
    p = os.path.join(HERE, '..', 'Assets', 'Cars', 'Shaders'); os.makedirs(p, exist_ok=True); s = '\n'.join(L); p = os.path.join(p, 'CarFinish.hlsl')
    if not os.path.exists(p) or open(p).read() != s: open(p, 'w', newline='\n').write(s)
if __name__ == '__main__':
    finishes()
    for m in sys.argv[1].split(','): run(m)
