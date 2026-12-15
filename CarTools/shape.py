"""Bare body review: shape.py <car> <outdir>. Judge the form before any detail."""
import sys, importlib, time, os
from core import *; import bl
car = importlib.import_module(sys.argv[1]); out = sys.argv[2]; t = time.time()
V, F = surface_nets(car.body, *car.BOX, .014, half=True); print(len(F), 'tris', round(time.time()-t, 1), 's'); V, F = bl.reduce(V, F, 9000, seam=True); V = project(car.body, V, 2); V[V[:, 1] < 1e-4, 1] = 0; s = Skin(car.body, V, F)
for a in (car.FA, car.RA):
    g = lambda P: np.hypot(P[:, 0]-a, P[:, 2]-car.WR)-car.AR; gate = lambda s: (s.centre()[:, 1] > .5) & (s.centre()[:, 2] < .8); s.refine(g, .03, gate); s.trim(g, 'arch', gate)
s.drop('arch'); V, F, N = s.take('skin'); print(len(F), 'half tris', round(time.time()-t, 1), 's', V.min(0), V.max(0))
views = sys.argv[3].split(',') if len(sys.argv) > 3 else ['front34', 'rear34', 'side', 'top', 'front', 'rear']
bl.studio((960, 540), 32); m = bl.mat('paint', (.45, .012, .02), .28, .35, 1) if 'red' in sys.argv else bl.mat('clay', (.42, .43, .45), .22, .2, .6); ty = bl.mat('tyre', (.02, .02, .02), .7)
for k in (0, 1): bl.add('b', V, F, N, m, k)
W = lathe([(0, -.12), (.25, -.12), (.25, -.128), (.325, -.125), (.34, -.11), (.34, .11), (.325, .125), (.25, .128), (.25, .11), (0, .09)], 48)
for x in (car.FA, car.RA):
    for k in (1, -1): v, f, n = W; bl.add('w', v*[car.WR/.34, car.TW/.256, car.WR/.34], f, n, ty, k < 0, (x, k*car.TR, car.WR))
P = []
for w in views: p = os.path.join(out, f'{car.ID}_shape_{w}.png'); bl.shoot(p, w); P.append(p)
bl.sheet(P, os.path.join(out, f'{car.ID}_shape.png')); print(round(time.time()-t, 1), 's')
