"""Detailed review render in Blender: review.py <car> <outdir> [views] [red]. Final pictures come from Unity."""
import sys, importlib, time, os
from core import *; import bl, detail
car = importlib.import_module(sys.argv[1]); out = sys.argv[2]; t = time.time(); lod = int(os.environ.get('LOD', 0)); b = detail.Build(car, lod); car.build(b); print('body', round(time.time()-t, 1), 's')
tris = sum(len(p['F']) for p in b.parts); by = {}
for p in b.parts: by[p['mat']] = by.get(p['mat'], 0)+len(p['F'])
print('body tris', tris, dict(sorted(by.items(), key=lambda a: -a[1])))
spin, fix = detail.wheel(lod=lod, **car.WHEEL); w = sum(len(p['F']) for p in spin+fix); print('wheel tris', w, [(p['mat'], len(p['F'])) for p in spin+fix], 'TOTAL', tris+4*w, round(time.time()-t, 1), 's')
b.parts = detail.fit(detail.slim(b.parts, lod), lod, 4*w); print('in game', sum(len(p['F']) for p in b.parts)+4*w)   # the thinned model the game gets
views = sys.argv[3].split(',') if len(sys.argv) > 3 and sys.argv[3] else ['front34', 'rear34', 'side', 'rear']; big = len(views) == 1; bl.studio((1600, 900) if big else (960, 540), 64 if big else 40)
EM = {1: (1, 1, 1, 12), 2: (1, .95, .85, 6), 4: (1, .02, .02, 5), 5: (1, .02, .02, 5), 9: (.3, .7, 1, .6)}
def M(m, l):
    c, me, sm, pat = detail.FIN[m]; a = 1
    if m == 'paint': c = getattr(car, 'PAINT', c)
    if m == 'glass': return bl.mat('glass', (.02, .025, .03), .02, 0, 0, .38)
    if m == 'cover': return bl.mat('cover', (.9, .9, .9), .02, 0, 0, .12)
    if m == 'smoke': return bl.mat('smoke', c, .02, 0, 0, .55)
    return bl.mat(f'{m}{l if l in EM else ""}', c, max(.02, (1-sm)**1.3), me, 1 if m == 'paint' else 0, 1, EM.get(l))
for p in b.parts: bl.add('p', p['V'], p['F'], p['N'], M(p['mat'], p['lamp']))
for x, front_ in ((car.FA, 1), (car.RA, 0)):
    for k in (1, -1):
        for p in spin+fix: bl.add('w', p['V']*[1, k, 1], p['F'][:, ::k], p['N']*[1, k, 1], M(p['mat'], 0), loc=(x, k*car.TR, car.WR))
P = []
for v in views: p = os.path.join(out, f'{car.ID}_{v}.png'); bl.shoot(p, v); P.append(p)
if not big: bl.sheet(P, os.path.join(out, f'{car.ID}_review.png'))
print(round(time.time()-t, 1), 's')
