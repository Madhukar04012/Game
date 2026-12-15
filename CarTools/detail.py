"""Car assembly: cuts, recesses, lamps, wheels, brakes and interiors shared by every car."""
from core import *
import bl
# opaque parts share one material and pick their finish from this table: colour (linear), metal, smoothness, pattern (0 none, 1 carbon, 2 mesh, 3 grain, 4 drilled disc)
FIN = {'paint': ((.35, .01, .015), .4, .9, 0), 'gloss': ((.008, .008, .009), 0, .92, 0), 'plastic': ((.022, .022, .024), 0, .38, 3), 'carbon': ((.03, .03, .033), .2, .88, 1), 'chrome': ((.75, .76, .78), 1, .93, 0), 'metal': ((.16, .165, .175), 1, .62, 0), 'steel': ((.42, .42, .43), 1, .66, 4),
       'gap': ((.002, .002, .002), 0, .1, 0), 'mesh': ((.012, .012, .013), .3, .5, 2), 'rubber': ((.012, .012, .012), 0, .3, 0), 'leather': ((.050, .049, .050), 0, .42, 3), 'accent': ((.23, .012, .016), 0, .42, 3), 'cloth': ((.085, .084, .086), 0, .12, 3), 'plate': ((.62, .62, .58), 0, .5, 0), 'ink': ((.02, .02, .025), 0, .4, 0),
       'caliper': ((.45, .012, .012), .1, .75, 0), 'rim': ((.10, .105, .115), 1, .74, 0), 'rimfar': ((.07, .07, .075), .6, .5, 0), 'rimlip': ((.55, .56, .58), 1, .86, 0), 'tyre': ((.014, .014, .015), 0, .28, 5), 'silver': ((.30, .31, .33), 1, .75, 0), 'mirror': ((.8, .82, .85), 1, .98, 0), 'screen': ((.02, .05, .08), 0, .9, 0), 'under': ((.010, .010, .010), 0, .2, 0),
       'white': ((.75, .78, .82), .0, .9, 6), 'red': ((.20, .004, .006), 0, .92, 6), 'amber': ((.45, .12, .01), 0, .9, 6), 'rglass': ((.012, .016, .020), 0, .97, 0), 'glass': ((.012, .016, .020), 0, .97, 0), 'cover': ((.6, .62, .65), 0, .97, 0), 'smoke': ((.03, .006, .008), 0, .97, 0), 'tan': ((.20, .088, .038), 0, .42, 3), 'flame': ((.42, .10, .012), 0, .42, 3)}
LAMP = dict(none=0, drl=1, low=2, high=3, tail=4, brake=5, reverse=6, ind=7, dash=9)      # 7 = left indicator, 8 = right (set when mirrored)

class Build:
    def __init__(s, car, lod=0):
        s.car, s.lod, s.parts = car, lod, []; s.f = car.body; s.q = (1, .42, .14, .04, .01)[lod]
    def add(s, V, F, N, mat, lamp='none', both=True, group='Body', uv=None):
        if len(F) == 0: return
        V, F, N = np.asarray(V, float), np.asarray(F, int), np.array(N, float); bad = ~(np.linalg.norm(N, axis=1) > .5)
        if bad.any():
            fn = np.cross(V[F[:, 1]]-V[F[:, 0]], V[F[:, 2]]-V[F[:, 0]]); W = np.zeros_like(V)
            for k in range(3): np.add.at(W, F[:, k], fn)
            W += [0, 0, 1e-12]; N[bad] = (W/np.linalg.norm(W, axis=1)[:, None])[bad]
        l = LAMP[lamp]; s.parts.append(dict(V=np.asarray(V, float), F=np.asarray(F, int), N=np.asarray(N, float), mat=mat, lamp=l, group=group, uv=uv))
        if both: s.parts.append(dict(V=V*[1, -1, 1], F=F[:, ::-1], N=N*[1, -1, 1], mat=mat, lamp=8 if l == 7 else l, group=group, uv=uv))
    def solid(s, f, lo, hi, h, tris, mat, lamp='none', both=True, group='Body', half=False, project_=True):
        """Mesh any field: used for mirrors, seats, spokes, fins. half=True: symmetric about y=0."""
        V, F = surface_nets(f, lo, hi, h, half); V, F = bl.reduce(V, F, max(12, int(tris*(s.q if s.lod else 1))), half)
        if project_: V2 = project(f, V, 2); V2[V[:, 1] == 0, 1] = 0 if half else V2[V[:, 1] == 0, 1]; V = V2
        s.add(V, F, normals(f, V), mat, lamp, both or half, group)
    # ----- skin -----
    def skin(s, tris, h):
        V, F = surface_nets(s.f, *s.car.BOX, h, half=True); V, F = bl.reduce(V, F, int(tris*.6) if s.lod < 3 else tris, seam=True); V = project(s.f, V, 3); V[V[:, 1] < 1e-4, 1] = 0; s.k = Skin(s.f, V, F); s.h = (.06, .11, .2, .5, 1)[s.lod]; s.k.tol = (.0012, .003, .008, .02, .05)[s.lod]
        if s.lod < 3: s.k.smooth(tris)
        return s.k
    def region(s, g, name, gate=None, only=('skin',), h=None, border=0, border_name=None):
        """Cut a region out of the paint; border keeps a ring of that width under another name (window seals, lamp surrounds)."""
        only = only+(() if not border else ()); gg = lambda k: k.on(*only) & (gate(k.centre(), k) if gate else True); s.k.refine(g, h or s.h, gg)
        if border: s.k.trim(g, border_name, gg); s.k.trim(g, name, lambda k: k.on(border_name) & gg_in(k, gate), value=-border)
        else: s.k.trim(g, name, gg)
    def gap(s, g, gate=None, w=.0045, depth=.009):
        """Panel gap: a real groove along g=0 in the paint."""
        if s.lod > 1: return
        gg = lambda k: k.on('skin') & (gate(k.centre(), k) if gate else True); s.k.refine(g, s.h*2, gg); s.k.trim(g, 'skin', gg)
        s.k.trim(g, 'gap', gg, snap=0, value=w/2); g2 = lambda k: k.on('gap') & (g(k.centre()) < 0) & (gate(k.centre(), k) if gate else True); s.k.trim(g, 'skin', g2, snap=0, value=-w/2)
    def rim_edges(s, *names):
        """Outline of a region as directed edges (region on the left), ignoring the mirror seam."""
        F = s.k.F[s.k.on(*names)]; E = np.concatenate([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]); S = set(map(tuple, E)); B = np.array([e for e in S if (e[1], e[0]) not in S]); y = s.k.V[B][:, :, 1]; return B[~(y < 1e-6).all(1)]
    def walls(s, B, move, mat, inward=True, **kw):
        """Side walls from an outline to where move() sends it: gives openings real thickness."""
        if len(B) == 0: return                                                                                                     # far levels can be too coarse to have the edge
        A, C = s.k.V[B[:, 0]], s.k.V[B[:, 1]]; A2, C2 = move(A), move(C); n = np.cross(C-A, A2-A); n /= np.maximum(np.linalg.norm(n, axis=1), 1e-12)[:, None]; m = len(B); V = np.concatenate([A, C, C2, A2]); i = np.arange(m)
        vn = {}                                                                                                                    # smooth the wall along the outline
        for k in range(m):
            for e in B[k]: vn[e] = vn.get(e, 0)+n[k]
        Na, Nc = np.array([vn[e] for e in B[:, 0]]), np.array([vn[e] for e in B[:, 1]]); un = lambda N: N/np.maximum(np.linalg.norm(N, axis=1), 1e-9)[:, None]; sm = lambda N: np.where((un(N)*n).sum(1)[:, None] > .75, un(N), n); Na, Nc = sm(Na), sm(Nc)
        s.add(V, np.concatenate([np.stack([i, i+m, i+2*m], 1), np.stack([i, i+2*m, i+3*m], 1)]), np.concatenate([Na, Nc, Nc, Na]), mat, **kw)
    def recess(s, name, d, depth, wall, floor, shrink=1.0, cover=None, drop=True, **kw):
        """Push a region into the body along d: intakes, lamp bowls, plate pockets. cover leaves a pane over the opening."""
        V, F, N = s.k.take(name)
        if len(F) == 0: print('empty region', name); return None
        d = np.array(d, float); d /= np.linalg.norm(d); c = V.mean(0)
        def mv(P): Q = P+d*depth; return c+d*depth+(Q-c-d*depth)*[1, shrink if c[1] > .15 else 1, shrink] if shrink != 1 else Q
        s.walls(s.rim_edges(name), mv, wall, **kw); s.add(mv(V), F, N, floor, **kw)
        if cover: s.add(V, F, N, cover, **kw)
        if drop: s.k.drop(name)
        return c, mv
    def finish(s, labels):
        """Turn the remaining labelled skin into parts."""
        if s.lod == 0: s.k.smooth(len(s.k.F)+1300, inner=True)                                      # the cuts leave long triangles in the paint
        for n in s.k.names:
            V, F, N = s.k.take(n)
            if len(F): s.add(V, F, N, labels.get(n, 'paint'))
        if s.lod < 2 and s.k.on('gap').any():                                                    # sink the middle of each gap
            pass
    def at(s, y, z, side='front'):
        """Point on the skin seen from the front, rear or side (then y is x)."""
        if side == 'front': return hit(s.f, (3.2, y, z), (-1, 0, 0), 3)
        if side == 'rear': return hit(s.f, (-3.4, y, z), (1, 0, 0), 3)
        if side == 'side': return hit(s.f, (y, 1.6, z), (0, -1, 0), 1.6)
        return hit(s.f, (y, z, 2.5), (0, 0, -1), 2.4)
    def n_at(s, p): return normals(s.f, np.array(p)[None])[0]
def gg_in(k, gate): return gate(k.centre(), k) if gate else np.ones(len(k.F), bool)

def basis(n, up=(0, 0, 1)):
    """Rows: right, up, outward for something sitting on the skin with normal n."""
    n = np.array(n, float); n /= np.linalg.norm(n); u = np.array(up, float)-np.dot(up, n)*n; u /= np.linalg.norm(u); return np.stack([np.cross(u, n), u, n])

# ---------- wheels (axle = y, outside = +y, centre at the origin) ----------
# name: spokes, half width at hub and rim, fork (how far each spoke opens into a Y), concave depth, twist, pocket (recess down the face)
STYLE = dict(split5=(5, .0190, .0140, .30, .045, 0, 0), y7=(7, .0120, .0085, .26, .058, 0, 0), five=(5, .034, .023, 0, .045, 0, 1), multi=(12, .0095, .0080, 0, .035, 0, 0), offroad=(6, .030, .025, 0, .012, 0, 1), mesh=(10, .0080, .0065, .30, .030, 0, 0), aero=(5, .058, .078, 0, .008, 0, 0), track=(9, .0080, .0070, .17, .055, 0, 0), muscle=(5, .030, .038, 0, .020, 0, 1), dish=(8, .0125, .0100, .22, .085, 0, 0))
def spokes(style, R, yo, seg):
    """Forged spokes with a flat face, bevelled edges and real depth, lofted from the hub to the rim."""
    n, w0, w1, fork, dish, twist, pocket = STYLE[style]; V, F, N = [], [], []; k = 0; r0 = .050; hb = .16 if fork else 0
    def yf(r): t = np.clip((r-r0)/(R-r0), 0, 1); return yo-.003-dish*(1-t**1.8)
    def sect(w, d):
        c = min(.0032, w*.3); p = [(-w*.8, -d), (-w, -c*1.4), (-w+c, 0)]
        if pocket: p += [(-w*.58, 0), (-w*.48, -.0055), (w*.48, -.0055), (w*.58, 0)]
        return np.array(p+[(w-c, 0), (w, -c*1.4), (w*.8, -d)])
    for i in range(n):
        for sgn in ((1, -1) if fork else (0,)):
            P = []
            for t in np.linspace(0, 1, seg+1):
                r = r0+(R-r0)*t; th = 2*np.pi*i/n+sgn*(fork*max(t-hb, 0)**.8*1.02+(w0/r0)*.72*(1-t)**3)+twist*t; P.append([r*np.cos(th), yf(r), r*np.sin(th)])
            P = np.array(P); T = np.gradient(P, axis=0); T /= np.linalg.norm(T, axis=1)[:, None]; S = np.cross([0, 1., 0], T); S /= np.linalg.norm(S, axis=1)[:, None]; U = np.cross(T, S); tt = np.linspace(0, 1, seg+1); rows = []
            for j in range(seg+1): q = sect(w0+(w1-w0)*tt[j], .030-.012*tt[j]); rows.append(P[j]+q[:, :1]*S[j]+q[:, 1:]*np.array([0, 1., 0]))
            rows = np.array(rows); m = rows.shape[1]
            for e in range(m-1):
                A, B = rows[:, e], rows[:, e+1]; nn = np.cross(B-A, T); nn /= np.maximum(np.linalg.norm(nn, axis=1), 1e-9)[:, None]; mid = (A+B)/2-(P-[0, .012, 0]); nn[(nn*mid).sum(1) < 0] *= -1
                L = seg+1; V += [A, B]; N += [nn, nn]; q = np.arange(seg); f = np.concatenate([np.stack([q, q+1, q+1+L], 1), np.stack([q, q+1+L, q+L], 1)])+k; F.append(f); k += 2*L
    V, F, N = np.concatenate(V), np.concatenate(F), np.concatenate(N); a = (np.cross(V[F[:, 1]]-V[F[:, 0]], V[F[:, 2]]-V[F[:, 0]])*N[F].mean(1)).sum(1); F[a < 0] = F[a < 0][:, ::-1]; return V, F, N
def wheel(style='split5', Rw=.34, Rr=.262, Tw=.256, lod=0, rim='rim', offroad=False, disc=.19):
    """Returns (spinning parts, fixed parts) for one left-hand wheel."""
    b = Build.__new__(Build); b.parts = []; b.lod = lod; b.q = 1; h = Tw/2; yo = h-.014; n = (40, 24, 14, 10, 6)[lod]; A = lambda p, m, k=n, uv=None: b.add(*lathe(p, k), m, both=False, uv=uv)
    s = Rw-Rr; g = .0075 if not offroad else .012; sh = .022 if not offroad else .014
    if lod < 2:
        T = [(Rr-.006, -h+.020), (Rr+.006, -h+.006), (Rr+s*.45, -h-.004), (Rw-sh, -h+.004), (Rw-sh*.35, -h+sh*.5), (Rw, -h+sh*1.2)]
        for c in (-.40, 0, .40) if lod == 0 else (): T += [(Rw, (c-.045)*h*1.0), (Rw, (c-.045)*h), (Rw-g, (c-.035)*h), (Rw-g, (c+.035)*h), (Rw, (c+.045)*h), (Rw, (c+.045)*h)]
        T += [(Rw, h-sh*1.2), (Rw-sh*.35, h-sh*.5), (Rw-sh, h-.004), (Rr+s*.45, h+.004), (Rr+.012, h-.002), (Rr+.006, h-.008), (Rr-.006, h-.020)]
    else: T = [(Rr, -h), (Rw-.02, -h), (Rw, -h+.03), (Rw, h-.03), (Rw-.02, h), (Rr, h)] if lod < 4 else [(Rw, -h), (Rw, h), (Rr, h)]
    A(T[::-1], 'tyre')
    if lod >= 3: A([(.0, yo-.03), (Rr, yo-.008)], 'rimfar'); return b.parts, []
    A([(Rr-.002, yo+.004), (Rr-.004, yo+.004), (Rr-.010, yo-.001), (Rr-.012, yo-.010), (Rr-.018, yo-.04), (Rr-.030, yo-.07), (Rr-.034, -h+.03), (Rr-.012, -h+.015)][::-1], 'rimlip' if not offroad else rim)                    # barrel
    dish = STYLE[style][4]; yh = yo-dish; b.add(*spokes(style, Rr-.020, yo, (6, 4, 2)[lod]), rim, both=False)
    A([(Rr-.008, yo-.030), (Rr-.026, yo-.030), (Rr-.026, yo-.030), (Rr-.028, yo-.010), (Rr-.028, yo-.010), (Rr-.024, yo-.004), (Rr-.024, yo-.004), (Rr-.014, yo-.002)][::-1], rim)                                  # inner ring the spokes land on
    A([(.030, yh-.002), (.030, yh-.002), (.062, yh+.001), (.062, yh+.001), (.067, yh-.005), (.067, yh-.005), (.069, yh-.034)], rim, max(n//2, 10)); A([(0, yh+.005), (.022, yh+.004), (.0275, yh-.001), (.0275, yh-.001), (.0300, yh-.006)], 'gloss', max(n//2, 8))
    if lod == 0:
        for i in range(5): a = 2*np.pi*(i+.5)/5; V, F, N = lathe([(0, .004), (.0058, .004), (.0058, .004), (.0070, .001), (.0070, .001), (.0075, -.004)], 6); b.add(V+[.047*np.cos(a), yh+.002, .047*np.sin(a)], F, N, 'chrome', both=False)
    yd = -.012 if not offroad else -.02; D = disc; k = (32, 20, 10)[lod]
    A([(.07, yd+.012), (.085, yd+.012), (.085, yd+.014), (D, yd+.014), (D, yd+.014), (D-.002, yd+.005), (D-.002, yd+.005), (D-.002, yd-.005), (D-.002, yd-.005), (D, yd-.014), (D, yd-.014), (.085, yd-.014)], 'steel', k); A([(.0, yd+.045), (.066, yd+.045), (.070, yd+.040), (.070, yd+.010)], 'metal', max(k//2, 12))
    spin = b.parts; b.parts = []
    if lod < 2:
        def cal(P):                                                                                                                  # six-piston style caliper gripping the rear edge of the disc
            r = np.hypot(P[:, 0], P[:, 2]); a = np.arctan2(P[:, 2], P[:, 0])-np.pi*.94; a = (a+np.pi) % (2*np.pi)-np.pi; q = np.abs(a)*r-.098; d = rmax(rmax(np.abs(r-(D-.018))-.034, q, .012), np.abs(P[:, 1]-yd)-.040, .010); d = np.maximum(d, -rmax(np.abs(r-(D-.032))-.037, np.abs(P[:, 1]-yd)-.017, .002))
            return d+.0035*step(.006, .002, np.abs(np.abs(a)*r-.035))*(np.abs(P[:, 1]-yd) > .02)
        v, t = surface_nets(cal, (-D-.04, yd-.05, -.13), (-.02, yd+.05, .14), .0045); v, t = bl.reduce(v, t, (380, 120)[lod]); v = project(cal, v, 2, .004); b.add(v, t, normals(cal, v), 'caliper', both=False)
    return spin, b.parts

def thin(p, n):
    from mathutils.kdtree import KDTree
    u, inv = np.unique(p['V'].round(4), axis=0, return_inverse=True); F = inv.ravel()[p['F']]; F = F[(F[:, 0] != F[:, 1]) & (F[:, 1] != F[:, 2]) & (F[:, 2] != F[:, 0])]; V, F = bl.reduce(u, F, n); V = np.clip(V, u.min(0), u.max(0)); t = KDTree(len(p['F'])); C = p['V'][p['F']].mean(1); N = p['N'][p['F']].mean(1)
    for i, c in enumerate(C): t.insert(c, i)
    t.balance(); fn = np.cross(V[F[:, 1]]-V[F[:, 0]], V[F[:, 2]]-V[F[:, 0]]); W = np.zeros_like(V)
    for k in range(3): np.add.at(W, F[:, k], fn)
    near = np.array([N[t.find(v)[1]] for v in V]); near = np.where(np.linalg.norm(near, axis=1)[:, None] > 1e-6, near, [0, 0, 1.]); l = np.linalg.norm(W, axis=1); W = np.where((l > 1e-12)[:, None], W/np.maximum(l, 1e-12)[:, None], near); W[(W*near).sum(1) < -.2] *= -1; p['V'], p['F'], p['N'], p['uv'] = V, F, W, None

def slim(parts, lod):
    """Thin out what is barely seen (arch liners, roof lining, seats) by edge collapse, keeping the original normals."""
    R = [dict(under=.35, cloth=.22, leather=.60, tan=.60, flame=.60), dict(under=.30, cloth=.30, leather=.55, tan=.55, flame=.55, accent=.5, metal=.6, plastic=.5), dict(under=.18, metal=.5), dict(under=.12), dict(under=.5, plastic=.45)][lod]
    for p in parts:
        if p['mat'] in R and len(p['F']) >= 40: thin(p, int(len(p['F'])*R[p['mat']]))
    return parts

CAP = (74500, 34300, 14700, 3900, 780)                       # whole-car triangle budget at each level, wheels included
def fit(parts, lod, wheels):
    """Hold the budget: thin the least noticed large parts until the car fits."""
    soft = {'cloth': 3, 'leather': 3, 'tan': 3, 'flame': 3, 'carbon': 1, 'plastic': 1, 'metal': 2, 'steel': 2, 'rimlip': 1} if lod < 4 else {'plastic': 1, 'gloss': 1, 'paint': 1, 'under': 3, 'carbon': 1}
    if lod < 1: soft.update(plastic=.5, tan=2, flame=2)        # arches, mirrors and the spare cover turn angular; seats show through the glass
    if lod < 2: del soft['carbon']                             # fins and wings show broken shading when thinned
    for _ in range(4):
        over = sum(len(p['F']) for p in parts)+wheels-CAP[lod]
        if over <= 0: break
        q = [p for p in parts if p['mat'] in soft and len(p['F']) >= 60]; w = np.array([len(p['F'])*soft[p['mat']] for p in q], float)
        for p, x in zip(q, w/w.sum()*over*1.1): thin(p, max(int(len(p['F'])-x), int(len(p['F'])*.45), 20))
    return parts

# ---------- interiors ----------
def interior(b, seat_x=-.36, floor=.20, seat_y=.37, belt=.90, style='sport', roof=1.2, dash_x=.46, back=-.95, rear_seats=False, width=.74):
    """Modular cabin: tub, seats, dash, wheel, console. Left-hand drive, because the game drives on the right."""
    if b.lod > 1: return
    ac = dict(sport='leather', super='flame', offroad='cloth')[style]; hide = dict(sport='tan', super='leather', offroad='tan')[style]; tone = dict(super='flame').get(style, 'tan'); q = 1 if b.lod == 0 else .4; W = width
    xf = dash_x+.45
    while xf > dash_x+.05 and min(hit(b.f, (xf, y, 2.5), (0, 0, -1), 2.4)[2] for y in (0, .4, W)) < belt+.02: xf -= .03                                   # stop the cabin box where the bonnet drops below it
    c = np.array([[back, 0, floor], [xf, 0, floor], [xf, W, floor], [back, W, floor], [back, 0, belt], [xf, 0, belt], [xf, W, belt], [back, W, belt]], float)
    for f, n, m in (((0, 1, 2, 3), (0, 0, 1), 'cloth'), ((3, 2, 6, 7), (0, -1, 0), 'leather'), ((1, 5, 6, 2), (-1, 0, 0), 'cloth'), ((0, 3, 7, 4), (1, 0, 0), 'cloth')):
        V = c[list(f)]; F = np.array([[0, 1, 2], [0, 2, 3]]); s = np.cross(V[1]-V[0], V[2]-V[0])@np.array(n, float); b.add(V, F if s > 0 else F[:, ::-1], np.tile(np.array(n, float), (4, 1)), m)
    xs = np.linspace(back-.55, xf, 12); yo = np.array([max(hit(b.f, (x, 1.6, belt), (0, -1, 0), 1.6)[1]-.018, W) for x in xs]); zt = np.array([min(belt, hit(b.f, (x, W, 2.5), (0, 0, -1), 2.4)[2]-.02) for x in xs]); i = np.arange(11); up = np.tile([0, 0, 1.], (24, 1))
    b.add(np.concatenate([np.stack([xs, 0*xs+W, zt], 1), np.stack([xs, yo, zt], 1)]), np.concatenate([np.stack([i, i+1, i+13], 1), np.stack([i, i+13, i+12], 1)]), up, 'leather')           # door tops: close the cabin up to the body
    j = xs <= back+.02; xb = np.append(xs[j], back); zb = np.append(zt[j], belt); k = len(xb); i = np.arange(k-1); b.add(np.concatenate([np.stack([xb, 0*xb, zb], 1), np.stack([xb, 0*xb+W, zb], 1)]), np.concatenate([np.stack([i, i+1, i+1+k], 1), np.stack([i, i+1+k, i+k], 1)]), np.tile([0, 0, 1.], (2*k, 1)), 'cloth')   # rear shelf
    def seat(P, x0=seat_x):
        x, y, z = P[:, 0]-x0, P[:, 1]-seat_y, P[:, 2]-floor-.10; ay = np.abs(y); rake = .30
        cu = rmax(rmax(np.abs(x-.02)-.27, ay-.235, .05), np.abs(z-.10-.10*x-.065*step(.11, .22, ay))-.065, .04)
        xb = x+.25+(z-.15)*rake; wd = .235-.05*step(.35, .62, z)-.02*step(.2, .0, z); bk = rmax(rmax(np.abs(xb-.075*step(.10, .21, ay)*step(.62, .40, z))-.055, ay-wd, .045), np.abs(z-.40)-.28, .06)
        hd = rmax(rmax(np.abs(x+.385)-.048, ay-.125, .04), np.abs(z-.735)-.085, .05); nk = rmax(rmax(np.abs(x+.385)-.02, ay-.06, .02), np.abs(z-.66)-.06, .02); return smin(smin(smin(cu, bk, .05), nk, .03), hd, .03)
    h = .015; b.solid(seat, (seat_x-.52, seat_y-.27, floor), (seat_x+.34, seat_y+.27, floor+1.0), h, 1500*q/b.q if b.lod else 1500, hide)
    for k in (-1, 1): b.solid(box((seat_x-.275, seat_y+k*.085, floor+.48), (.012, .03, .20), .010, rot('y', -16.7)), (seat_x-.45, seat_y-.16, floor+.2), (seat_x-.12, seat_y+.16, floor+.75), .009, 60, ac)
    def dash(P):
        x, y, z = P[:, 0]-dash_x, np.abs(P[:, 1]), P[:, 2]-belt; t = -.005-.06*step(-.02, -.22, x)+.045*bell(P[:, 1], seat_y, .17)*bell(x, -.10, .10); return rmax(rmax(rmax(y-W+.005, z-t, .03), -.24-x-.10*step(-.05, -.22, z), .03), np.maximum(x-.40, -.30-z-.35*np.maximum(x+.1, 0)), .03)
    b.solid(dash, (dash_x-.40, 0, belt-.40), (dash_x+.45, W+.03, belt+.08), .018, 700*q/b.q if b.lod else 700, 'leather', half=False, both=False, project_=False) if False else b.solid(lambda P: np.maximum(np.minimum(dash(P), dash(P*[1, -1, 1])), b.f(P)+.03), (dash_x-.40, -W-.03, belt-.40), (dash_x+.45, W+.03, belt+.08), .018, 900, 'leather', both=False)
    b.solid(rbox3((dash_x-.12, 0, floor+.16), (.60, .095, .155), .03, -6), (dash_x-.80, -.12, floor), (dash_x+.55, .12, floor+.45), .015, 260, 'leather', both=False); b.solid(box((dash_x-.50, 0, floor+.335), (.022, .018, .05), .012), (dash_x-.54, -.03, floor+.27), (dash_x-.46, .03, floor+.41), .006, 80, 'metal', both=False)
    R = rot('y', 12); sc = (dash_x-.275, 0, belt-.055); b.solid(box(sc, (.008, .13, .065), .006, R), (sc[0]-.04, -.15, sc[2]-.09), (sc[0]+.04, .15, sc[2]+.09), .008, 60, 'gloss', both=False); V = np.array([[-.0095, y, z] for y, z in ((-.12, -.056), (.12, -.056), (.12, .056), (-.12, .056))])@R+sc; b.add(V, np.array([[0, 2, 1], [0, 3, 2]]), np.tile(np.array([-1., 0, 0])@R, (4, 1)), 'screen', 'dash', both=False)
    V = np.array([[0, y, z] for y, z in ((-.115, -.04), (.115, -.04), (.115, .04), (-.115, .04))])@rot('y', 18)+[dash_x-.205, seat_y, belt+.000]; b.add(V, np.array([[0, 2, 1], [0, 3, 2]]), np.tile(np.array([-1., 0, 0])@rot('y', 18), (4, 1)), 'screen', 'dash', both=False)
    for k in range(4): b.add(*(lambda V, F, N: (V+[dash_x-.245, (-.62, -.22, .20, .66)[k], belt-.10], F, N))(*rings(.034)), 'metal', both=False)                                                          # round vents
    cen = np.array([dash_x-.42, seat_y, belt-.085]); T = rot('y', 22); a = np.linspace(0, 2*np.pi, 32 if b.lod == 0 else 16, endpoint=False); rw = .178; ring = np.stack([0*a, rw*np.cos(a), rw*np.sin(a)*np.where(np.sin(a) < -.8, .93, 1)], 1)@T+cen; b.add(*tube(ring, .0145, 8 if b.lod == 0 else 5, closed_=True), 'leather', both=False)
    b.solid(union(box((0, 0, 0), (.022, .055, .045), .018), box((.004, 0, .0), (.008, .170, .015), .006), box((.004, 0, -.08), (.008, .017, .085), .006), k=.02), (-.03, -.18, -.175), (.03, .18, .06), .008, 300, 'plastic', both=False); p = b.parts[-1]; p['V'], p['N'] = p['V']@T+cen, p['N']@T
    b.add(*tube([cen, cen+np.array([.30, 0, -.06])], .03, 8), 'plastic', both=False)
    for k in (-.07, .03): b.solid(box((dash_x+.02, seat_y+k, floor+.17), (.008, .03, .05), .005, rot('y', 30)), (dash_x-.04, seat_y+k-.04, floor+.1), (dash_x+.08, seat_y+k+.04, floor+.25), .008, 40, 'metal', both=False)
    b.solid(box((dash_x-.22, W-.05, belt-.33), (.40, .045, .035), .02), (dash_x-.66, W-.11, belt-.40), (dash_x+.2, W+.01, belt-.27), .015, 90, tone); b.solid(box((dash_x-.02, W-.03, belt-.16), (.045, .02, .010), .006), (dash_x-.08, W-.06, belt-.18), (dash_x+.04, W, belt-.14), .006, 40, 'chrome')
    s = seat_x-.46; b.add(*tube([(s, seat_y+.12, floor+.78), (s+.10, seat_y+.115, floor+.72), (s+.28, seat_y+.02, floor+.42), (s+.36, seat_y-.17, floor+.26)], .011, 4), 'flame' if style == 'super' else 'accent')   # belts
    b.add(*blade([(dash_x-.243, y, belt-.050) for y in np.linspace(-W+.07, W-.07, 5)], .004, .006), 'silver', both=False)   # dash trim line
    if rear_seats:
        f = lambda P: seat(P*[1, 1, 1], seat_x-.90); b.solid(f, (seat_x-1.42, seat_y-.27, floor), (seat_x-.56, seat_y+.27, floor+1.0), .018, 900, hide)
def rbox3(c, s, r, deg): return box(c, s, r, rot('y', deg))
def rings(r): V, F, N = lathe([(0, .004), (r*.3, .004), (r*.3, .012), (r*.45, .012), (r*.45, 0), (r*.85, 0), (r*.85, .008), (r, .008), (r, -.01)], 14); R = np.array([[0, 0, 1], [-1, 0, 0], [0, 1, 0.]]); return V@R, F if np.linalg.det(R) > 0 else F[:, ::-1], N@R

def liner(b, names=('skin', 'frit', 'gap'), z0=.93, d=.022, mat='cloth', x0=-9):
    """Inside of the roof and pillars, so the cabin has thickness behind the glass."""
    if b.lod > 1: return
    m = b.k.on(*names) & (b.k.centre()[:, 0] > x0) & (b.k.V[b.k.F][:, :, 2].max(1) > z0) & ((b.k.centre()[:, 2] > z0) | (b.k.centre()[:, 1] > .55)); F = b.k.F[m]; u, i = np.unique(F, return_inverse=True); V = b.k.V[u]; N = normals(b.k.f, V); V = V-N*d; V[:, 2] = np.where(V[:, 2] < z0, z0-.035, V[:, 2])   # one straight lower edge, tucked behind the cabin walls
    b.add(V, i.reshape(-1, 3)[:, ::-1], -N, mat)
def text(b, s, size, at, R, mat='chrome', depth=.003, font=None):
    """Raised lettering. R rows = reading direction, up, outward."""
    import bpy
    if b.lod > 1: return
    c = bpy.data.curves.new('t', 'FONT'); c.body = s; c.size = size; c.extrude = depth/2; c.align_x = 'CENTER'; c.align_y = 'CENTER'; c.resolution_u = 2 if b.lod == 0 else 1; c.space_character = 1.25; c.offset = size*.012; o = bpy.data.objects.new('t', c); bpy.context.collection.objects.link(o); m = o.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh(); m.calc_loop_triangles()
    V = np.array([v.co for v in m.vertices]); F = np.array([t.vertices for t in m.loop_triangles]); bpy.data.objects.remove(o); V = V[F].reshape(-1, 3); F = np.arange(len(V)).reshape(-1, 3); n = np.cross(V[F[:, 1]]-V[F[:, 0]], V[F[:, 2]]-V[F[:, 0]]); n /= np.maximum(np.linalg.norm(n, axis=1), 1e-12)[:, None]; k = n[:, 2] > -.5; F, n = F[k], n[k]
    V, F = V[F].reshape(-1, 3), np.arange(3*len(F)).reshape(-1, 3); b.add(V@R+at, F, np.repeat(n, 3, 0)@R, mat, both=False)

# ---------- small shapes ----------
def shelf(b, f, O, D, out, z, th, mat, depth=.16, half=False):
    """Thin carbon shelf that follows the body's plan outline (splitter, side blades): a clean swept strip. O, D = rays in plan that find the outline."""
    g = lambda P: f(np.stack([P[:, 0], P[:, 1], 0*P[:, 2]+.21], 1))-out; E = np.array([hit(g, (o[0]+3*d[0], o[1]+3*d[1], z), (-d[0], -d[1], 0), 3) for o, d in zip(O, D)]); I = E-np.array([[d[0], d[1], 0] for d in D])*depth
    T = np.gradient(E, axis=0); n = np.stack([T[:, 1], -T[:, 0], 0*T[:, 0]], 1); n /= np.linalg.norm(n, axis=1)[:, None]; n[(n*(E-I)).sum(1) < 0] *= -1; u = np.array([0, 0, 1.]); k = len(E); c = th*.5; i = np.arange(k-1)
    for A, B, N in ((I+u*th, E-n*c+u*th, 0*n+u), (E-n*c+u*th, E+u*.2*th, n*.7+u*.7), (E+u*.2*th, E-u*th, n), (E-n*c-u*th, I-u*th, 0*n-u), (E-u*th, E-n*c-u*th, n*.5-u*.8)):
        N = N/np.linalg.norm(N, axis=1)[:, None]; V = np.concatenate([A, B]); F = np.concatenate([np.stack([i, i+1, i+1+k], 1), np.stack([i, i+1+k, i+k], 1)]); N = np.concatenate([N, N]); a = (np.cross(V[F[:, 1]]-V[F[:, 0]], V[F[:, 2]]-V[F[:, 0]])*N[F].mean(1)).sum(1); F[a < 0] = F[a < 0][:, ::-1]; b.add(V, F, N, mat)
    if not half: e = [(I[j]+u*th, E[j]+u*th, E[j]-u*th, I[j]-u*th, T[j]*s) for j, s in ((0, -1), (k-1, 1))]; [b.add(np.array(q[:4]), orient(np.array(q[:4]), np.array([[0, 1, 2], [0, 2, 3]]), q[4]), np.tile(q[4]/np.linalg.norm(q[4]), (4, 1)), mat) for q in e]
def splitter(b, f, ox, out, z, th=.0065):
    """Front shelf from the centre line round to just ahead of the wheel."""
    n = (22, 14, 8, 5, 3)[b.lod]; a = np.linspace(0, np.pi/2, n); shelf(b, f, [(ox, 0)]*n, np.stack([np.cos(a), np.sin(a)], 1), out, z, th, 'carbon')
def blades(b, f, x0, x1, out, z, th=.0065): n = (14, 8, 5, 3, 2)[b.lod]; shelf(b, f, [(x, 0) for x in np.linspace(x0, x1, n)], [(0, 1)]*n, out, z, th, 'carbon')
def place(m, p, R):
    """Put a lathe (axis y) at p with its outward end along R[2]."""
    V, F, N = m; M = np.stack([R[0], R[2], -R[1]]); return V@M+np.array(p), F if np.linalg.det(M) > 0 else F[:, ::-1], N@M
def orient(V, F, n): a = np.cross(V[F[:, 1]]-V[F[:, 0]], V[F[:, 2]]-V[F[:, 0]])@np.array(n, float); F = F.copy(); F[a < 0] = F[a < 0][:, ::-1]; return F
def quad(p, R, w, h): V = np.array([[-w, -h, 0], [w, -h, 0], [w, h, 0], [-w, h, 0]])@R+p; F = np.array([[0, 1, 2], [0, 2, 3]]); return V, orient(V, F, R[2]), np.tile(R[2], (4, 1))
def disc_(p, n, r, k): R = basis(n); a = np.linspace(0, 2*np.pi, k, endpoint=False); V = np.concatenate([[p], p+r*(np.outer(np.cos(a), R[0])+np.outer(np.sin(a), R[1]))]); i = np.arange(1, k+1); return V, orient(V, np.stack([0*i, i, i % k+1], 1), R[2]), np.tile(R[2], (k+1, 1))
def oval(y, z, a, b, n): t = np.linspace(0, 2*np.pi, n, endpoint=False); c, s = np.cos(t), np.sin(t); return np.stack([y+a*np.sign(c)*np.abs(c)**.75, z+b*np.sign(s)*np.abs(s)**.75], 1)
def ell(P, c, r): q = (P-np.array(c))/np.array(r); d = (np.abs(q)**2.6).sum(1)**(1/2.6); return (d-1)*min(r)
def blade(path, a, b, up=(0, 0, 1)):
    """Bar with a rounded box section along a path: a = half depth, b = half height."""
    P = np.array(path, float); T = np.gradient(P, axis=0); T /= np.linalg.norm(T, axis=1)[:, None]; U = np.array(up, float)-T*(T@np.array(up, float))[:, None]; U /= np.linalg.norm(U, axis=1)[:, None]; S = np.cross(T, U); t = np.arange(8)*np.pi/4+np.pi/8; c, s = np.cos(t), np.sin(t); n = len(P); cc, ss = np.sign(c)*np.abs(c)**.35, np.sign(s)*np.abs(s)**.35
    V = (P[:, None]+S[:, None]*(a*cc)[None, :, None]+U[:, None]*(b*ss)[None, :, None]).reshape(-1, 3); N = S[:, None]*(c/a)[None, :, None]+U[:, None]*(s/b)[None, :, None]; N = (N/np.linalg.norm(N, axis=2)[..., None]).reshape(-1, 3); F = []
    for i in range(n-1): A = i*8+np.arange(8); B = i*8+(np.arange(8)+1) % 8; F += [np.stack([A, B, B+8], 1), np.stack([A, B+8, A+8], 1)]
    for i, s in ((0, -1), (n-1, 1)): b0 = len(V); V = np.concatenate([V, V[i*8:i*8+8]]); N = np.concatenate([N, np.tile(T[i]*s, (8, 1))]); j = np.arange(1, 7); F.append(np.stack([0*j, j, j+1], 1)+b0)
    F = np.concatenate(F); a_ = (np.cross(V[F[:, 1]]-V[F[:, 0]], V[F[:, 2]]-V[F[:, 0]])*N[F].mean(1)).sum(1); F[a_ < 0] = F[a_ < 0][:, ::-1]; return V, F, N
def lens(b, path, a, h, lamp='none', both=True):
    """Red strip in a black surround, so it stands out from red and orange paint."""
    P = np.array(path, float); e = P.copy(); e[0] += (P[0]-P[1])/np.linalg.norm(P[0]-P[1])*.007; e[-1] += (P[-1]-P[-2])/np.linalg.norm(P[-1]-P[-2])*.007
    b.add(*blade(e+[.0025, 0, 0], a, h+.006), 'gloss', both=both); b.add(*blade(P, a, h), 'red', lamp, both=both)
def lamp_block(b, y0, y1, z0, z1, back, proud, slant, n):
    """Slanted light block that follows the curve of the tail, standing proud of the recessed panel."""
    ys = np.linspace(0, 1, n+1); P = [];
    for t in ys:
        for z, s in ((z0, 0), (z1, 1)): y = y0+(y1-y0)*t+slant*s; P.append(b.at(min(y, .93), (z0+z1)/2, 'rear')*[1, 1, 0]+[0, 0, z])
    P = np.array(P).reshape(-1, 2, 3); f = P+[back-proud, 0, 0]; r = P+[back+.03, 0, 0]; V, F, N = [], [], []
    def q(a, b_, c, d, n_): k = len(V); V.extend([a, b_, c, d]); N.extend([n_]*4); F.extend([(k, k+1, k+2), (k, k+2, k+3)])
    for i in range(n): m = np.cross(f[i+1, 0]-f[i, 0], f[i, 1]-f[i, 0]); m = -m if m[0] > 0 else m; m /= np.linalg.norm(m); q(f[i, 0], f[i+1, 0], f[i+1, 1], f[i, 1], m); q(f[i, 1], f[i+1, 1], r[i+1, 1], r[i, 1], np.array([0, 0, 1.])); q(f[i, 0], f[i+1, 0], r[i+1, 0], r[i, 0], np.array([0, 0, -1.]))
    q(f[0, 0], f[0, 1], r[0, 1], r[0, 0], np.array([0, -1., 0])); q(f[-1, 0], f[-1, 1], r[-1, 1], r[-1, 0], np.array([0, 1., 0])); V, F, N = np.array(V), np.array(F), np.array(N); a = (np.cross(V[F[:, 1]]-V[F[:, 0]], V[F[:, 2]]-V[F[:, 0]])*N[F].mean(1)).sum(1); F[a < 0] = F[a < 0][:, ::-1]; return V, F, N
def shield(p, R, w, h):
    """Fictional emblem: a shield with a raised chevron."""
    def f(P): q = (P-p)@R.T; x, y, z = np.abs(q[:, 0]), q[:, 1], q[:, 2]; d = rmax(rmax(x*.93-.36*np.minimum(y+h*.2, 0)-w*.8, y-h*.8, .006), np.abs(z)-.005, .002); v = np.abs(y+.2*h-x*.9)-.0045; return np.minimum(d, rmax(rmax(v, x-w*.6, .002), np.abs(z)-.0085, .002))
    return f
def wipe(b, x, y): p = hit(b.f, (x, y, 2.5), (0, 0, -1), 2.4); return p+normals(b.f, p[None])[0]*.008
