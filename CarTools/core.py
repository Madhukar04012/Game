"""Surface toolkit for Apex Coast cars.
A body is a smooth field f(P) (negative inside). We mesh it, reduce it to a triangle budget, then cut windows, lamps,
panel gaps and arches into it along exact curves. Normals always come from the field, so reflections stay smooth at
every detail level. Axes: x forward, y left, z up, metres; x=0 mid-wheelbase, z=0 ground. Only y>=0 is built, then mirrored."""
import numpy as np

# ---------- curves ----------
class Sp:
    """Natural cubic spline through (x, value) pairs: curvature-continuous; straight lines outside the ends."""
    def __init__(s, *p):
        p = sorted(p); s.x = np.array([a[0] for a in p], float); s.y = np.array([a[1] for a in p], float); n = len(p)
        h = np.diff(s.x); A = np.eye(n); b = np.zeros(n)
        for i in range(1, n-1):
            A[i, i-1:i+2] = h[i-1], 2*(h[i-1]+h[i]), h[i]; b[i] = 6*((s.y[i+1]-s.y[i])/h[i]-(s.y[i]-s.y[i-1])/h[i-1])
        s.m = np.linalg.solve(A, b) if n > 2 else np.zeros(n)
    def __call__(s, x):
        x = np.asarray(x, float); i = np.clip(np.searchsorted(s.x, x)-1, 0, len(s.x)-2); h = s.x[i+1]-s.x[i]; q = np.clip(x, s.x[0], s.x[-1])
        a = (s.x[i+1]-q)/h; b = 1-a; r = a*s.y[i]+b*s.y[i+1]+((a**3-a)*s.m[i]+(b**3-b)*s.m[i+1])*h*h/6
        d0 = (s.y[1]-s.y[0])/(s.x[1]-s.x[0])-(s.x[1]-s.x[0])*s.m[1]/6; d1 = (s.y[-1]-s.y[-2])/(s.x[-1]-s.x[-2])+(s.x[-1]-s.x[-2])*s.m[-2]/6
        return r+np.where(x < s.x[0], (x-s.x[0])*d0, 0)+np.where(x > s.x[-1], (x-s.x[-1])*d1, 0)

def step(a, b, x): t = np.clip((x-a)/(b-a), 0, 1); return t*t*t*(t*(6*t-15)+10)      # C2 smoothstep
def bell(x, c, w): return np.exp(-((x-c)/w)**2)
def sabs(x, e): return np.sqrt(x*x+e*e)-e                                              # |x| with a small radius: a crease
def rmax(a, b, r, p=2.3):
    """Intersection with a rounded edge of radius r (p>2 eases into the curve, so highlights flow instead of snapping)."""
    u = np.maximum(a+r, 0)/r; v = np.maximum(b+r, 0)/r
    return np.minimum(np.maximum(a, b), -r)+r*(u**p+v**p+1e-12)**(1/p)
def rmin(a, b, r): return -rmax(-a, -b, r)                                             # union with a filleted inner corner
def smin(a, b, k): h = np.maximum(k-np.abs(a-b), 0)/k; return np.minimum(a, b)-h*h*h*k/6

def grad(f, P, h=4e-4):
    G = np.empty_like(P)
    for k in range(3):
        d = np.zeros(3); d[k] = h; G[:, k] = (f(P+d)-f(P-d))/(2*h)
    return G
def normals(f, P): G = grad(f, P); return G/np.maximum(np.linalg.norm(G, axis=1), 1e-9)[:, None]
def project(f, P, it=4, lim=0.02):
    P = P.copy()
    for _ in range(it):
        G = grad(f, P); st = f(P)[:, None]*G/np.maximum((G*G).sum(1), .05)[:, None]; n = np.linalg.norm(st, axis=1)[:, None]
        P -= st*np.minimum(1, lim/np.maximum(n, 1e-9))
    return P

# ---------- meshing ----------
def surface_nets(f, lo, hi, h, half=False):
    """Quads on f=0. half=True starts the y grid at -h/2 so the first row lands exactly on the mirror plane."""
    lo = np.array(lo, float); hi = np.array(hi, float)
    if half: lo[1] = -h/2
    n = np.ceil((hi-lo)/h).astype(int)+1; ax = [lo[k]+h*np.arange(n[k]) for k in range(3)]; D = np.empty(n, np.float32)
    Y, Z = np.meshgrid(ax[1], ax[2], indexing='ij'); yz = np.stack([Y.ravel(), Z.ravel()], 1)
    for i in range(0, n[0], 8):
        xs = ax[0][i:i+8]; P = np.empty((len(xs)*len(yz), 3)); P[:, 0] = np.repeat(xs, len(yz)); P[:, 1:] = np.tile(yz, (len(xs), 1))
        D[i:i+8] = f(P).reshape(len(xs), n[1], n[2])
    S = D < 0; c = [S[a:n[0]-1+a, b:n[1]-1+b, d:n[2]-1+d] for a in (0, 1) for b in (0, 1) for d in (0, 1)]
    t = sum(x.astype(np.int8) for x in c); act = np.argwhere((t > 0) & (t < 8)); idx = -np.ones(n-1, int); idx[tuple(act.T)] = np.arange(len(act))
    acc = np.zeros((len(act), 3)); cnt = np.zeros(len(act)); co = np.array([(a, b, d) for a in (0, 1) for b in (0, 1) for d in (0, 1)])
    val = np.stack([D[tuple((act+o).T)] for o in co], 1)
    for i in range(8):
        for k in range(3):
            if co[i][k]: continue
            j = i+(4 >> k); a, b = val[:, i], val[:, j]; m = (a < 0) != (b < 0); w = np.where(m, a/np.where(m, a-b, 1), 0)
            p = np.tile(co[i].astype(float), (len(act), 1)); p[:, k] += w; acc[m] += p[m]; cnt[m] += 1
    V = lo+h*(act+acc/cnt[:, None]); Q = []
    for k in range(3):
        u, v = (k+1) % 3, (k+2) % 3; sl = [slice(None)]*3; a = D[tuple(sl[:k]+[slice(0, -1)]+sl[k+1:])] < 0; b = D[tuple(sl[:k]+[slice(1, None)]+sl[k+1:])] < 0
        e = np.argwhere(a != b); e = e[(e[:, u] > 0) & (e[:, v] > 0) & (e[:, u] < n[u]-1) & (e[:, v] < n[v]-1)]; out = a[tuple(e.T)]
        du = np.eye(3, dtype=int)[u]; dv = np.eye(3, dtype=int)[v]; q = np.stack([idx[tuple((e-du-dv).T)], idx[tuple((e-dv).T)], idx[tuple(e.T)], idx[tuple((e-du).T)]], 1)
        q[~out] = q[~out][:, ::-1]; Q.append(q)
    Q = np.concatenate(Q); V = project(f, V, 4, h); 
    if half: V[act[:, 1] == 0, 1] = 0
    return V, np.concatenate([Q[:, [0, 1, 2]], Q[:, [0, 2, 3]]])

class Skin:
    """Triangle skin on a field, with a label per face. Cuts follow exact curves; both sides share the same vertices."""
    def __init__(s, f, V, F): s.f, s.V, s.F = f, V, F; s.L = np.zeros(len(F), int); s.lock = np.zeros(len(V), bool); s.names = ['skin']; s.tol = .0007
    def copy(s):
        c = Skin(s.f, s.V.copy(), s.F.copy()); c.L, c.lock, c.names, c.tol = s.L.copy(), s.lock.copy(), list(s.names), s.tol; return c
    def lab(s, n):
        if n not in s.names: s.names.append(n)
        return s.names.index(n)
    def edges(s):
        E = np.sort(np.concatenate([s.F[:, [0, 1]], s.F[:, [1, 2]], s.F[:, [2, 0]]]), 1); U, inv = np.unique(E, axis=0, return_inverse=True); return U, inv.reshape(3, -1).T
    def centre(s): return s.V[s.F].mean(1)
    def fnormal(s):
        a, b, c = (s.V[s.F[:, i]] for i in range(3)); n = np.cross(b-a, c-a); return n/np.maximum(np.linalg.norm(n, axis=1), 1e-12)[:, None]
    def _split(s, inv, new, owner):
        """Re-triangulate: new[e] is the vertex on edge e or -1. Returns the parent face of each new face."""
        m = new[inv]; F = s.F; k = (m >= 0).sum(1); out = [F[k == 0]]; par = [np.where(k == 0)[0]]
        for r in range(3):
            i, j, l = r, (r+1) % 3, (r+2) % 3                         # edge i = (Fi,Fj)
            w = np.where((k == 1) & (m[:, i] >= 0))[0]; a, b, c, x = F[w, i], F[w, j], F[w, l], m[w, i]
            out += [np.stack([a, x, c], 1), np.stack([x, b, c], 1)]; par += [w, w]
            w = np.where((k == 2) & (m[:, j] < 0))[0]; a, b, c, x, y = F[w, i], F[w, j], F[w, l], m[w, i], m[w, l]    # a is the lone corner
            d1 = np.linalg.norm(s.V[x]-s.V[c], axis=1) < np.linalg.norm(s.V[b]-s.V[y], axis=1)
            out += [np.stack([a, x, y], 1), np.where(d1[:, None], np.stack([x, b, c], 1), np.stack([x, b, y], 1)), np.where(d1[:, None], np.stack([x, c, y], 1), np.stack([b, c, y], 1))]; par += [w]*3
        w = np.where(k == 3)[0]; a, b, c = F[w].T; x, y, z = m[w].T
        out += [np.stack(t, 1) for t in ((a, x, z), (x, b, y), (z, y, c), (x, y, z))]; par += [w]*4
        s.F = np.concatenate(out); par = np.concatenate(par); s.L = s.L[par]; return par
    def _add(s, P, lock):
        seam = P[:, 1] < 1e-7; P = project(s.f, P, 2); P[seam, 1] = 0; i = len(s.V); s.V = np.concatenate([s.V, P]); s.lock = np.concatenate([s.lock, np.full(len(P), lock)]); return np.arange(i, i+len(P))
    def refine(s, g, h, gate=None, reach=0.25, it=6):
        """Shorten edges near the curve g=0 so it stays round."""
        for _ in range(it):
            E, inv = s.edges(); ok = np.zeros(len(E), bool); fg = gate(s) if gate else np.ones(len(s.F), bool); ok[inv[fg].ravel()] = True
            A, B = s.V[E[:, 0]], s.V[E[:, 1]]; l = np.linalg.norm(A-B, axis=1); ga, gb = g(A), g(B); near = (np.minimum(np.abs(ga), np.abs(gb)) < reach*l) | ((ga < 0) != (gb < 0))
            m = ok & near & (l > h)
            if not m.any(): break
            new = -np.ones(len(E), int); new[m] = s._add((A[m]+B[m])/2, False); s._split(inv, new, None)
        return s
    def smooth(s, tris, it=8, inner=False):
        """Spend triangles where the true normal strays most from the interpolated one: that is what bends reflections.
        inner=True, for use after the cuts: only edges between two paint faces, so outlines and recess walls stay joined."""
        for k in range(it):
            n = int((tris-len(s.F))/2/(it-k))
            if n < 8: break
            E, inv = s.edges(); A, B = s.V[E[:, 0]], s.V[E[:, 1]]; M = project(s.f, (A+B)/2, 1); a = normals(s.f, A)+normals(s.f, B); a /= np.maximum(np.linalg.norm(a, axis=1), 1e-9)[:, None]; l = np.linalg.norm(A-B, axis=1)
            e = np.linalg.norm(normals(s.f, M)-a, axis=1)*l; e[l < .02] = 0
            if inner: e[(np.bincount(inv[s.L == 0].ravel(), minlength=len(E)) < 2) | s.lock[E].all(1)] = 0
            w = np.argsort(-e)[:n]; w = w[e[w] > 0]
            new = -np.ones(len(E), int); new[w] = s._add((A[w]+B[w])/2, False); s._split(inv, new, None)
        return s
    def trim(s, g, name, gate=None, snap=0.16, value=0.0):
        """Cut along g=value; faces inside (g<value) that pass the gate get the label."""
        fg = gate(s) if gate else np.ones(len(s.F), bool); E, inv = s.edges(); ok = np.zeros(len(E), bool); ok[inv[fg].ravel()] = True
        for _ in range(2):                                                              # a chord can cross the curve twice: give it a midpoint first
            A, B = s.V[E[:, 0]], s.V[E[:, 1]]; a, b, c = g(A)-value, g(B)-value, g((A+B)/2)-value; m = ok & (a*b > 0) & (a*c < 0) & (np.linalg.norm(A-B, axis=1) > .006)
            if not m.any(): break
            new = -np.ones(len(E), int); new[m] = s._add((A[m]+B[m])/2, False); fg = fg[s._split(inv, new, None)]; E, inv = s.edges(); ok = np.zeros(len(E), bool); ok[inv[fg].ravel()] = True
        l = np.linalg.norm(s.V[E[:, 0]]-s.V[E[:, 1]], axis=1); ml = np.full(len(s.V), 9.); np.minimum.at(ml, E[ok, 0], l[ok]); np.minimum.at(ml, E[ok, 1], l[ok])
        G = g(s.V)-value; near = (np.abs(G) < snap*ml) & (ml < 9) & ~s.lock
        a, b = np.full(len(s.V), 999), np.full(len(s.V), -1); np.minimum.at(a, s.F.ravel(), np.repeat(s.L, 3)); np.maximum.at(b, s.F.ravel(), np.repeat(s.L, 3)); near &= a == b       # never drag points that already outline another cut
        if near.any():
            P = s.V[near]; seam = P[:, 1] < 1e-7; gg = lambda q: g(q)-value
            for _ in range(2):
                d = grad(gg, P); n = normals(s.f, P); d -= (d*n).sum(1)[:, None]*n; d[seam, 1] = 0; P = P-gg(P)[:, None]*d/np.maximum((d*d).sum(1), .2)[:, None]
            P = project(s.f, P, 2); P[seam, 1] = 0; good = np.linalg.norm(P-s.V[near], axis=1) < 0.4*ml[near]; w = np.where(near)[0][good]; s.V[w] = P[good]; G[w] = 0; s.lock[w] = True
        G[np.abs(G) < 1e-6] = 0; a, b = G[E[:, 0]], G[E[:, 1]]; m = ok & (a*b < 0); new = -np.ones(len(E), int)
        if m.any():
            A, B, t = s.V[E[m, 0]], s.V[E[m, 1]], (a[m]/(a[m]-b[m]))[:, None]; new[m] = s._add(A+(B-A)*t, True)
        par = s._split(inv, new, None); fg = fg[par]; G = np.concatenate([G, np.zeros(len(s.V)-len(G))]); gv = lambda q: g(q)-value
        for _ in range(6):                                                              # bend the cut onto the true curve: split only its own edges, only where they miss it
            E, inv = s.edges(); ok = np.zeros(len(E), bool); ok[inv[fg].ravel()] = True; c = G[s.F]; hi = np.zeros(len(E), bool); lo = hi.copy(); hi[inv[c.max(1) > 0].ravel()] = True; lo[inv[c.min(1) < 0].ravel()] = True
            A, B = s.V[E[:, 0]], s.V[E[:, 1]]; M = (A+B)/2; l = np.linalg.norm(A-B, axis=1); m = ok & hi & lo & (G[E] == 0).all(1) & (l > s.tol*6); w = np.where(m)[0]; e = np.abs(gv(M[w])); w = w[(e > s.tol) & (e < .45*l[w])]
            if len(w) == 0: break
            P = M[w]; seam = P[:, 1] < 1e-7
            for _ in range(3):
                d = grad(gv, P); n = normals(s.f, P); d -= (d*n).sum(1)[:, None]*n; d[seam, 1] = 0; P = P-gv(P)[:, None]*d/np.maximum((d*d).sum(1), .2)[:, None]; P = project(s.f, P, 1)
            good = np.linalg.norm(P-M[w], axis=1) < .5*l[w]; w, P = w[good], P[good]
            if len(w) == 0: break
            new = -np.ones(len(E), int); new[w] = s._add(P, True); q = s._split(inv, new, None); fg, par = fg[q], par[q]; G = np.concatenate([G, np.zeros(len(s.V)-len(G))])
        c = G[s.F]; inside = np.where(np.abs(c).max(1) < 1e-9, g(s.centre())-value, c[np.arange(len(c)), np.abs(c).argmax(1)]) < 0
        s.L[inside & fg] = s.lab(name); return s
    def on(s, *names): return np.isin(s.L, [s.names.index(n) for n in names if n in s.names])
    def take(s, *names):
        """(V, F, N) of the faces with these labels."""
        F = s.F[s.on(*names)]; u, inv = np.unique(F, return_inverse=True); V = s.V[u]; return V, inv.reshape(-1, 3), normals(s.f, V) if len(V) else V
    def drop(s, *names): k = ~s.on(*names); s.F, s.L = s.F[k], s.L[k]; return s

# ---------- outlines ----------
def outline(*pts, r=0.02, n=5):
    """Closed polygon with rounded corners. Points are (u, v) or (u, v, radius)."""
    P = [np.array(p[:2], float) for p in pts]; R = [p[2] if len(p) > 2 else r for p in pts]; out = []; m = len(P)
    for i in range(m):
        a, b, c = P[i-1], P[i], P[(i+1) % m]; u, v = a-b, c-b; lu, lv = np.linalg.norm(u), np.linalg.norm(v); u, v = u/lu, v/lv; ang = np.arccos(np.clip(u@v, -1, 1))
        if R[i] < 1e-4 or ang > 3.1: out.append(b); continue
        d = min(R[i]/np.tan(ang/2), lu*.48, lv*.48); p, q = b+u*d, b+v*d
        for t in np.linspace(0, 1, n+1): out.append((1-t)**2*p+2*t*(1-t)*b+t*t*q)
    return np.array(out)
def closed(*pts, n=8):
    """Closed smooth curve through the points (Catmull-Rom)."""
    P = np.array(pts, float); out = []; m = len(P)
    for i in range(m):
        a, b, c, d = P[i-1], P[i], P[(i+1) % m], P[(i+2) % m]
        for t in np.arange(n)/n: out.append(.5*(2*b+(c-a)*t+(2*a-5*b+4*c-d)*t*t+(3*b-a-3*c+d)*t**3))
    return np.array(out)
def sd(poly, u, v):
    """Signed distance to a closed polygon, negative inside."""
    p = np.stack([u, v], 1); A = poly; B = np.roll(poly, -1, 0); d = np.full(len(p), 1e9); ins = np.zeros(len(p), bool)
    for a, b in zip(A, B):
        e = b-a; w = p-a; t = np.clip((w@e)/max(e@e, 1e-12), 0, 1); d = np.minimum(d, ((w-t[:, None]*e)**2).sum(1))
        c = (a[1] > p[:, 1]) != (b[1] > p[:, 1]); ins ^= c & (p[:, 0] < (b[0]-a[0])*(p[:, 1]-a[1])/(b[1]-a[1] if b[1] != a[1] else 1e-12)+a[0])
    return np.where(ins, -1, 1)*np.sqrt(d)
def side(poly): return lambda P: sd(poly, P[:, 0], P[:, 2])       # drawn in the side view (x, z)
def front(poly): return lambda P: sd(poly, P[:, 1], P[:, 2])      # front or rear view (y, z)
def plan(poly): return lambda P: sd(poly, P[:, 0], P[:, 1])       # top view (x, y)

def hit(f, o, d, t1=3.0, n=400):
    """First point where the ray o + t d enters the field."""
    o, d = np.array(o, float), np.array(d, float); d /= np.linalg.norm(d); t = np.linspace(0, t1, n); v = f(o+t[:, None]*d); i = np.argmax(v < 0)
    if v[i] >= 0: raise ValueError(f'ray {o} {d} misses')
    a, b = t[max(i-1, 0)], t[i]
    for _ in range(30):
        m = (a+b)/2
        if f((o+m*d)[None])[0] < 0: b = m
        else: a = m
    return o+b*d

# ---------- simple solids ----------
def box(c, s, r=0.005, R=None):
    """Field of a rounded box at c with half sizes s; R = optional 3x3 rotation (rows are the box axes)."""
    c, s = np.array(c, float), np.array(s, float)
    def f(P):
        q = P-c; q = q@np.array(R).T if R is not None else q; q = np.abs(q)-(s-r); return np.linalg.norm(np.maximum(q, 0), axis=1)+np.minimum(q.max(1), 0)-r
    return f
def capsule(a, b, r0, r1=None):
    a, b = np.array(a, float), np.array(b, float); r1 = r0 if r1 is None else r1
    def f(P): w = P-a; e = b-a; t = np.clip(w@e/(e@e), 0, 1); return np.linalg.norm(w-t[:, None]*e, axis=1)-(r0+(r1-r0)*t)
    return f
def union(*fs, k=None):
    def f(P):
        v = fs[0](P)
        for g in fs[1:]: v = np.minimum(v, g(P)) if not k else smin(v, g(P), k)
        return v
    return f
def rot(axis, deg):
    a = np.radians(deg); c, s = np.cos(a), np.sin(a); return np.array({'x': [[1, 0, 0], [0, c, s], [0, -s, c]], 'y': [[c, 0, -s], [0, 1, 0], [s, 0, c]], 'z': [[c, s, 0], [-s, c, 0], [0, 0, 1]]}[axis])

def lathe(prof, n, axis='y', flat=False):
    """Revolve (radius, offset) points round the axle. Returns V, F, N with smooth normals (split sharp corners by doubling points)."""
    p = np.array(prof, float); k = len(p); a = np.linspace(0, 2*np.pi, n, endpoint=False); C, S = np.cos(a), np.sin(a)
    V = np.stack([np.outer(C, p[:, 0]), np.tile(p[:, 1], (n, 1)), np.outer(S, p[:, 0])], 2).reshape(-1, 3)
    t = np.zeros_like(p); s = np.diff(p, axis=0); l = np.linalg.norm(s, axis=1); s = s/np.maximum(l, 1e-9)[:, None]; s[l < 1e-6] = 0; t[:-1] += s; t[1:] += s; t /= np.maximum(np.linalg.norm(t, axis=1), 1e-9)[:, None]
    nr, ny = -t[:, 1], t[:, 0]; N = np.stack([np.outer(C, nr), np.tile(ny, (n, 1)), np.outer(S, nr)], 2).reshape(-1, 3); F = []
    for i in range(k-1):
        if l[i] < 1e-6: continue
        a0 = np.arange(n)*k+i; b0 = np.roll(np.arange(n), -1)*k+i; F += [np.stack([a0, b0, b0+1], 1), np.stack([a0, b0+1, a0+1], 1)]
    F = np.concatenate(F); fn = np.cross(V[F[:, 1]]-V[F[:, 0]], V[F[:, 2]]-V[F[:, 0]]); good = np.linalg.norm(fn, axis=1) > 1e-12; F, fn = F[good], fn[good]
    flip = (fn*N[F].mean(1)).sum(1) < 0; F[flip] = F[flip][:, ::-1]; return V, F, N

def tube(path, r, n=8, caps=True, closed_=False):
    """Round tube along a path (exhausts, roll bars, rails, light guides)."""
    P = np.array(path, float); m = len(P); T = np.roll(P, -1, 0)-np.roll(P, 1, 0) if closed_ else np.gradient(P, axis=0); T /= np.linalg.norm(T, axis=1)[:, None]; r = np.broadcast_to(r, m)
    u = np.cross(T[0], [0, 0, 1.]) if abs(T[0][2]) < .9 else np.cross(T[0], [1., 0, 0]); V, N = [], []; a = np.linspace(0, 2*np.pi, n, endpoint=False)
    for i in range(m):
        u = u-(u@T[i])*T[i]; u /= np.linalg.norm(u); w = np.cross(T[i], u); d = np.outer(np.cos(a), u)+np.outer(np.sin(a), w); V.append(P[i]+d*r[i]); N.append(d)
    F = []; R = m if closed_ else m-1
    for i in range(R):
        A = i*n+np.arange(n); B = i*n+(np.arange(n)+1) % n; o = (((i+1) % m)-i)*n; F += [np.stack([A, B, B+o], 1), np.stack([A, B+o, A+o], 1)]
    V, N, F = np.concatenate(V), np.concatenate(N), np.concatenate(F)
    if caps and not closed_:
        for i, s in ((0, -1), (m-1, 1)):
            b = len(V); V = np.concatenate([V, V[i*n:i*n+n]]); N = np.concatenate([N, np.tile(T[i]*s, (n, 1))]); k = np.arange(1, n-1); t = np.stack([0*k, k, k+1], 1)+b; F = np.concatenate([F, t if s > 0 else t[:, ::-1]])
    return V, F, N

def selftest():
    f = lambda P: np.linalg.norm(P, axis=1)-.5; V, F = surface_nets(f, (-.6, 0, -.6), (.6, .6, .6), .04, half=True); s = Skin(f, V, F)
    assert abs(np.linalg.norm(V, axis=1)-.5).max() < 1e-6 and (V[:, 1] >= 0).all() and (s.fnormal()*s.centre()).sum(1).min() > 0
    def area(s, *n): a = s.V[s.F]; a = np.linalg.norm(np.cross(a[:, 1]-a[:, 0], a[:, 2]-a[:, 0]), axis=1)/2; return a[s.on(*n)].sum() if n else a.sum()
    A = area(s); s.trim(lambda P: P[:, 2]-.1, 'low'); assert abs(area(s)-A) < .02*A and abs(area(s, 'low')/(np.pi*.5*.6)-1) < .01, area(s, 'low')/(np.pi*.5*.6)
    E, inv = s.edges(); c = np.bincount(inv.ravel()); b = c == 1; assert c.max() == 2 and (s.V[E[b]][:, :, 1] < 1e-6).all()       # only the mirror seam is open
    for V, F, N in (lathe([(.1, 0), (.2, 0), (.2, .1)], 12), tube([(0, 0, 0), (1, 0, 0)], .1)): assert (np.cross(V[F[:, 1]]-V[F[:, 0]], V[F[:, 2]]-V[F[:, 0]])*N[F].mean(1)).sum(1).min() > 0
    print('core selftest ok')
if __name__ == '__main__': selftest()
