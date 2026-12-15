"""Triangles per material at each detail level: stats.py <car> [levels]."""
import sys, importlib, time, detail
car = importlib.import_module(sys.argv[1])
for lod in map(int, sys.argv[2] if len(sys.argv) > 2 else '01234'):
    t = time.time(); b = detail.Build(car, lod); car.build(b); detail.slim(b.parts, lod); by = {}
    for p in b.parts: by[p['mat']] = by.get(p['mat'], 0)+len(p['F'])
    s, f = detail.wheel(lod=lod, **car.WHEEL); w = {}
    for p in s+f: w[p['mat']] = w.get(p['mat'], 0)+len(p['F'])
    print('LOD', lod, 'total', sum(by.values())+4*sum(w.values()), 'body', sum(by.values()), dict(sorted(by.items(), key=lambda a: -a[1])), 'wheel', sum(w.values()), w, round(time.time()-t), 's')
