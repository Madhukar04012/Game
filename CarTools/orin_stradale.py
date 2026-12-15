"""Orin Stradale: mid-engine. Cabin far forward, flying buttresses round a louvred engine cover, side channels into big intakes, cut-off tail with high twin pipes."""
from core import *
from detail import *
ID = 'OrinStradale'
FA, RA, TR, WR, TW = 1.325, -1.325, .84, .34, .27           # from cars_full.json, not changed
NOSE, TAIL, HW, H = 2.123, -2.427, 1.0, 1.17
AR = .372

top = Sp((2.2, .47), (1.9, .585), (1.6, .675), (1.325, .738), (1.0, .785), (.6, .825), (0, .852), (-.6, .872), (-1.1, .892), (-1.6, .905), (-2.1, .918), (-2.45, .930))
plan_w = Sp((2.1, .885), (1.9, .945), (1.6, .982), (1.325, .992), (1.0, .972), (.5, .930), (0, .918), (-.5, .945), (-.95, .990), (-1.325, 1.0), (-1.75, .992), (-2.1, .965), (-2.42, .925))
fender_h = Sp((2.2, 0), (1.9, .045), (1.45, .092), (1.15, .085), (.75, .03), (.3, 0), (-.5, .01), (-.95, .065), (-1.35, .095), (-1.8, .060), (-2.2, .018), (-2.45, 0))
fender_y = Sp((2.1, .72), (1.4, .79), (.6, .80), (-.6, .82), (-1.4, .835), (-2.4, .78))
crease_z = Sp((2.1, .50), (1.325, .64), (.6, .60), (0, .585), (-.6, .70), (-1.325, .755), (-2.0, .78), (-2.4, .79))
nose_z = Sp((.05, 2.01), (.11, 2.085), (.2, 2.116), (.3, 2.122), (.40, 2.103), (.50, 2.04), (.60, 1.92), (.75, 1.68))
tail_z = Sp((.1, -2.12), (.22, -2.25), (.36, -2.345), (.50, -2.375), (.66, -2.372), (.80, -2.378), (.89, -2.412), (.95, -2.44))
roof = Sp((1.6, .52), (1.25, .665), (.95, .825), (.62, .985), (.32, 1.098), (.04, 1.155), (-.22, 1.17), (-.52, 1.148), (-.9, 1.075), (-1.35, .985), (-1.8, .905), (-2.3, .82))
glass_w = Sp((1.3, .64), (.9, .735), (.4, .80), (-.1, .80), (-.55, .775), (-1.0, .745), (-1.5, .70), (-2.1, .62))
BELT = .83

def tub(P):
    x, y, z = P[:, 0], np.abs(P[:, 1]), P[:, 2]; nose = step(.9, 1.25, x)*step(2.12, 1.75, x)
    t = top(x)-.028*(y/.9)**2+fender_h(x)*bell(y, fender_y(x), .16)-nose*.010*bell(y, .34, .11)                        # low nose between tall front fenders, two air channels
    c = crease_z(x); w = plan_w(x); d = z-c; s = w-.60*np.maximum(d, 0)**2; mid = step(1.0, .5, x)*step(-1.0, -.55, x)
    s = s-sabs(d, .010)*np.where(d > 0, .20, .05+.10*mid)
    s = s-.105*step(.85, -.50, x)*step(-.80, -.58, x)*bell(z, .625-.05*step(.6, -.5, x), .115)                          # channel that deepens along the door and ends in the intake
    s = s+mid*.055*bell(z, .17, .075)
    for a in (FA, RA): s = s+.010*bell(np.hypot(x-a, z-WR), AR+.005, .032)
    f = nose_z(z)-.10*(y/.8)**2-.20*(y/.95)**5; r = tail_z(z)+.035*(y/.8)**2+.10*(y/.95)**6; b = .108+.02*step(1.8, 1.4, x)+.060*step(-1.65, -2.35, x)
    g = rmax(y-s, z-t, .050+.04*step(1.5, 2.0, x)); g = rmax(g, x-f, .06); g = rmax(g, r-x, .022); return rmax(g, b-z, .03)
def xs_(P): return P[:, 0]+.34*P[:, 1]**2*np.tanh((P[:, 0]+.15)/.35)
def cab_side(x, z): d = z-BELT; return glass_w(x)-.38*d-.60*np.maximum(d, 0)**2
def cabin(P):
    x, y, z = P[:, 0], np.abs(P[:, 1]), P[:, 2]; t = roof(xs_(P))-.070*y*y-.10*y**4
    t = t-.150*step(-.50, -.74, x)*step(.55, .41, y)*step(-2.05, -1.35, x)                                               # valley between the buttresses
    return rmax(rmax(rmax(y-cab_side(x, z), z-t, .065), .66-z, .02), -2.12-x, .05)
def body(P): x = P[:, 0]; return smin(tub(P), cabin(P), .035+.11*step(-.8, -1.6, x))
BOX = ((-2.50, 0, .04), (2.20, 1.08, 1.24))

# ---------- details ----------
def edge(x, off):
    """Height where the side glass meets the roof at x, lowered by off."""
    z = np.linspace(BELT, 1.2, 400); y = cab_side(np.full(400, x), z); t = roof(x+.34*y*y*np.tanh((x+.15)/.35))-.070*y*y-.10*y**4; return float(z[np.argmin(np.abs(t-z))])-off
def wscreen(P): xs = xs_(P); return rmax(rmax(xs-1.00, .13-xs, .04), np.abs(P[:, 1])-cab_side(P[:, 0], P[:, 2])+.058, .05)
REAR_G = outline((-.525, -.1), (-.525, .36, .05), (-.735, .345, .04), (-.735, -.1))
WIN = outline((.45, .880, .02), *[(x, edge(x, .030), .06) for x in (.33, .20, -.02, -.22, -.40)], (-.60, 1.03, .03), (-.50, .900, .05), (-.10, .882, .1), (.25, .879, .1), r=.03)   # starts where the roof edge rises above the belt, or the outline crosses itself
LAMP_F = outline((.555, .505, .012), (.745, .500, .05), (.885, .585, .05), (.935, .730, .012), (.882, .728, .02), (.800, .620, .06), (.690, .558, .05), (.565, .548, .012))
GRILLE = outline((-.30, .170), (.30, .170), (.36, .300), (-.36, .300), r=.03)
DUCT = outline((.46, .170), (.86, .185), (.885, .400, .03), (.70, .405, .05), (.43, .290, .03), r=.03)
MESHP = outline((-.70, .575), (.70, .575), (.915, .665), (.925, .845), (-.925, .845), (-.915, .665), r=.03)
PLATE = outline((-.275, .395), (.275, .395), (.265, .525), (-.265, .525), r=.015)
DIFF = outline((-.80, .02), (.80, .02), (.70, .345), (-.70, .345), r=.04)
INTAKE = outline((-.595, .475, .03), (-.600, .735, .04), (-.790, .775, .03), (-.815, .55, .05), r=.03)
LOUV = outline((-.83, -.1), (-.83, .355, .03), (-1.60, .300, .04), (-1.60, -.1))
DOOR = outline((.80, 1.05), (.835, .72, .1), (.800, .225, .05), (-.36, .225, .10), (-.545, .50, .15), (-.575, 1.05))
HOOD = outline((1.02, -.1), (1.00, .56, .04), (1.50, .545, .2), (1.88, .42, .08), (1.93, -.1))
ENG = outline((-.79, -.1), (-.79, .425, .03), (-1.75, .375, .05), (-2.28, .60, .05), (-2.28, -.1))
FBUMP = outline((1.55, -.1), (1.610, .53, .03), (1.86, .600, .05), (2.6, .600), (2.6, -.1)); RBUMP = outline((-1.56, -.1), (-1.655, .565, .03), (-2.8, .565), (-2.8, -.1))

def build(b):
    q = b.lod; b.skin((5600, 1500, 720, 300, 60)[q], .013); k = b.k
    for a in (FA, RA): b.region(lambda P, a=a: np.hypot(P[:, 0]-a, P[:, 2]-WR)-AR, 'arch', lambda c, k: (c[:, 1] > .5) & (c[:, 2] < .78))
    W = b.rim_edges('arch'); up = W[(k.V[W][:, :, 2] > .115).all(1) & (np.abs(np.hypot(np.abs(k.V[W][:, :, 0])-FA, k.V[W][:, :, 2]-WR)-AR) < .004).all(1)]
    b.walls(up, lambda P: np.stack([P[:, 0], 0*P[:, 1]+.52, P[:, 2]], 1), 'under'); k.drop('arch')
    for a in (FA, RA): m = (24, 14, 10, 8, 6)[q]; t = np.linspace(0, 2*np.pi, m+1); V = np.stack([a+AR*np.cos(t), 0*t+.535, np.clip(WR+AR*np.sin(t), .11, .690)], 1); V = np.concatenate([[[a, .535, WR]], V]); i = np.arange(1, m+1); b.add(V, np.stack([0*i, i+1, i], 1), np.tile([0, 1., 0], (m+2, 1)), 'under')
    b.region(side(WIN), 'sglass', lambda c, k: (c[:, 1] > .4) & (c[:, 2] > .84), border=.016, border_name='frit'); b.region(wscreen, 'wglass', lambda c, k: (c[:, 2] > .78) & (c[:, 0] > 0), border=.026, border_name='frit'); b.region(plan(REAR_G), 'rglass', lambda c, k: (c[:, 2] > .86), border=.020, border_name='frit')
    if q == 4: b.finish(dict(sglass='gloss', wglass='gloss', rglass='gloss', frit='gloss')); return
    fr = lambda c, k: c[:, 0] > 1.4; rr = lambda c, k: c[:, 0] < -1.95
    b.region(front(LAMP_F), 'lampf', fr, border=.006, border_name='lampf_edge'); b.region(front(MESHP), 'band', rr, border=.008, border_name='band_edge'); b.region(plan(LOUV), 'louv', lambda c, k: c[:, 2] > .8, border=.008, border_name='louv_edge')
    b.region(side(INTAKE), 'intake', lambda c, k: c[:, 1] > .7, border=.006, border_name='gedge')
    if q < 3:
        b.region(front(GRILLE), 'grille', fr, border=.009, border_name='gedge'); b.region(front(DUCT), 'duct', fr, border=.008, border_name='gedge'); b.region(front(PLATE), 'plate', rr); b.region(front(DIFF), 'diff', rr)
    b.region(lambda P: P[:, 2]-.185-.175*step(-1.70, -2.10, P[:, 0]), 'sill', h=.2)
    b.gap(side(DOOR), lambda c, k: (c[:, 1] > .6) & (c[:, 2] < .93)); b.gap(plan(HOOD), lambda c, k: (c[:, 2] > .5) & (c[:, 0] > .95)); b.gap(plan(ENG), lambda c, k: (c[:, 2] > .8) & (c[:, 0] < -.7))
    b.gap(side(FBUMP), lambda c, k: c[:, 0] > 1.5); b.gap(side(RBUMP), lambda c, k: (c[:, 0] < -1.5) & (c[:, 1] > .5)); b.gap(lambda P: np.hypot(P[:, 0]+1.05, P[:, 2]-.835)-.055, lambda c, k: (c[:, 1] > .7) & (c[:, 2] < .95))
    if q < 3:
        # front: hooked lamp with one projector, two light blades that follow the hook
        dep = np.array([-1, -.12, -.35]); dep /= np.linalg.norm(dep); b.recess('lampf', dep, .060, 'gloss', 'gloss', shrink=.95, cover='cover'); n = (20, 10, 6)[q]
        for y, z in ((.640, .531), (.735, .545)):
            p = b.at(y, z)+dep*.042; R = basis((1, .12, .05)); b.add(*place(lathe([(0, .010), (.010, .008), (.0155, .003), (.0175, -.004)], n), p, R), 'white', 'low'); b.add(*place(lathe([(.0175, -.004), (.0185, .004), (.0185, .004), (.022, .004), (.022, .004), (.024, -.02)], n), p, R), 'silver')
        t = np.linspace(0, 1, (16, 8, 5)[q]); hook = np.array([(.575, .518), (.70, .514), (.80, .545), (.868, .607), (.908, .710)]); ks = np.linspace(0, 1, 5); Y, Z = Sp(*zip(ks, hook[:, 0]))(t), Sp(*zip(ks, hook[:, 1]))(t)
        b.add(*tube([b.at(y, z)+dep*.014 for y, z in zip(Y, Z)], .0048, 6), 'white', 'drl'); b.add(*tube([b.at(y-.030, z+.012)+dep*.026 for y, z in zip(Y[len(Y)//2:], Z[len(Y)//2:])], .0042, 5), 'amber', 'ind')
        b.recess('grille', (-1, 0, 0), .09, 'gloss', 'mesh'); b.recess('duct', (-1, -.1, 0), .13, 'carbon', 'mesh')
        b.add(*blade([b.at(y, .295)+[-.030, 0, 0] for y in np.linspace(.50, .84, 7)], .030, .0055), 'carbon'); b.add(*blade([b.at(y, .235)+[-.035, 0, 0] for y in np.linspace(.48, .85, 7)], .030, .0055), 'carbon')
        b.solid(shield((b.at(0, .470)+[.002, 0, 0]), basis(b.n_at(b.at(0, .470))), .027, .034), b.at(0, .470)-.05, b.at(0, .470)+.05, .0032, 320, 'chrome', both=False)
    # side intake with a carbon blade standing in it
    b.recess('intake', (-1, -.75, 0), .16 if q < 3 else .08, 'carbon', 'gap')
    if q < 3: b.solid(box((-.70, .880, .62), (.075, .005, .110), .004, rot('z', 18)@rot('y', -8)), (-.80, .86, .48), (-.58, .96, .76), .009, 150, 'carbon')
    # engine cover: slats over a dark bay, engine visible between them
    b.recess('louv', (0, 0, -1), .07, 'carbon', 'gap')
    for i in range((6, 6, 4, 0)[q]):
        n = (6, 6, 4, 1)[q]; x = -.885-.64*i/(n-1); w = .345-.050*i/(n-1); p = [hit(b.f, (x, y, 2.5), (0, 0, -1), 2.4)+[0, 0, -.006] for y in np.linspace(-w, w, (9, 5, 3)[q])]; b.add(*blade(p, .036, .004, up=(-.42, 0, .90)), 'carbon', both=False)
    if q < 2:
        for y in (-.14, .14): b.solid(box((-1.2, y, .835), (.26, .055, .03), .012), (-1.50, y-.08, .78), (-.90, y+.08, .88), .016, 110, 'red', both=False)
    splitter(b, tub, 1.62, .022, .108); blades(b, tub, -.91, .91, .014, .112)
    # low wing on two pylons (the catalogue gives this car a small wing)
    wing = lambda P: rmax(rmax(np.abs(P[:, 2]-1.010-.030*step(.72, .86, P[:, 1])*-1-.16*(-2.30-P[:, 0])-.0)-.010*step(-2.46, -2.30, P[:, 0])-.0035, np.abs(P[:, 0]+2.315)-.105, .006), P[:, 1]-.84, .02)
    b.solid(wing, (-2.45, 0, .94), (-2.18, .95, 1.10), .010, 420, 'carbon', half=True); b.solid(box((-2.28, .52, .975), (.055, .006, .065), .004), (-2.36, .49, .89), (-2.20, .55, 1.06), .008, 70, 'carbon')
    if q < 3:
        # rear: open mesh panel, two converging light blades each side with the brake bar between them, twin high pipes
        b.recess('band', (1, 0, 0), .055, 'gloss', 'mesh'); n = (8, 5, 3)[q]; pt = lambda y, z, o=.0: np.array([b.at(min(y, .93), .72, 'rear')[0]+o, y, z])
        ln = lambda p0, p1, o, m: [pt(p0[0]+(p1[0]-p0[0])*t, p0[1]+(p1[1]-p0[1])*t, o) for t in np.linspace(0, 1, m)]
        b.add(*blade(ln((.300, .822), (.900, .812), .010, n), .016, .0075), 'red', 'tail'); b.add(*blade(ln((.500, .632), (.890, .722), .010, n), .016, .0075), 'red', 'tail')                                           # two light blades closing towards the corner
        b.add(*blade(ln((.500, .746), (.850, .768), .018, n), .014, .022), 'red', 'brake'); b.add(*blade(ln((.500, .688), (.635, .712), .018, 4), .012, .0095), 'white', 'reverse'); b.add(*blade(ln((.655, .716), (.850, .742), .018, 5), .012, .0080), 'amber', 'ind')
        for y in (.105,): b.add(*place(lathe([(0, -.16), (.052, -.16), (.052, -.16), (.054, -.006), (.056, 0), (.061, 0), (.064, -.007), (.064, -.16)], (30, 16, 8)[q]), np.array([-2.392, y, .655]), basis((-1, 0, .02))), 'rimlip'); b.add(*disc_((-2.355, y, .655), (-1, 0, 0), .052, 14), 'gap')
        b.recess('plate', (1, 0, 0), .020, 'gloss', 'gloss'); p = b.at(0, .455, 'rear')+[.014, 0, 0]; R = basis(b.n_at(b.at(0, .455, 'rear'))*[1, 0, 1]); b.add(*quad(p, R, .245, .050), 'plate', both=False); text(b, 'APX 702', .060, p+R[2]*.002, R, 'ink', .001)
        b.recess('diff', (1, 0, .12), .20, 'carbon', 'carbon')
        for y in (.09, .27, .45): b.solid(box((-2.10, y, .222), (.18, .0055, .080), .003, rot('y', 15)), (-2.36, y-.02, .06), (-1.90, y+.02, .35), .008, 70, 'carbon')
        b.add(*blade([b.at(y, .378, 'rear')+b.n_at(b.at(y, .378, 'rear'))*.003 for y in np.linspace(.62, .80, 9)], .005, .011), 'red'); b.add(*tube([np.array([hit(b.f, (-3.3, y, .872), (1, 0, 0))[0]-.003, y, .872]) for y in np.linspace(-.20, .20, 13)], .0075, 6), 'red', 'brake', both=False)
        for z, s, sz in ((.548, 'ORIN', .040),): p = b.at(0, z, 'rear'); text(b, s, sz, p, basis(b.n_at(p)), 'chrome')
        # mirrors on slim arms, flush handle, wiper, fuel cap
        mir = lambda P: smin(rmax(ell(P, (.585, 1.000, .935), (.090, .105, .055)), (P[:, 0]-.585)*-1-.045+.15*(P[:, 1]-1.0), .006), capsule((.66, .78, .850), (.61, .945, .920), .011)(P), .025); b.solid(mir, (.46, .74, .80), (.75, 1.12, 1.01), .0075, 600, 'carbon'); V = np.array([[.538+.15*(y-1.0), y, z] for y, z in oval(1.0, .935, .090, .043, 18)]); V = np.concatenate([[V.mean(0)], V]); i = np.arange(1, 19); F = np.stack([0*i, i, i % 18+1], 1); n = np.array([-1, .15, 0])/1.011; b.add(V, orient(V, F, n), np.tile(n, (19, 1)), 'mirror')
        b.add(*tube([(.655, 1.050, .935), (.635, 1.088, .935)], .004, 5), 'amber', 'ind'); b.add(*blade([b.at(x, .770, 'side')+[0, .002, 0] for x in np.linspace(-.28, -.46, 6)], .008, .008), 'gloss'); b.add(*blade([wipe(b, 1.02-.34*y*y, y) for y in np.linspace(-.10, .58, 9)], .006, .009), 'plastic', both=False)
    interior(b, seat_x=-.10, floor=.150, belt=.83, dash_x=.66, back=-.58, width=.73, style='super'); liner(b, z0=.88, x0=-1.0)
    k.L[k.on('sill') & (k.fnormal()[:, 2] < -.75)] = k.lab('under')
    b.finish(dict(sglass='glass', wglass='glass', rglass='rglass', frit='gloss', gap='gap', lampf='white', lampf_edge='gloss', band='red', band_edge='gloss', louv='gap', louv_edge='carbon', gedge='carbon', intake='gap', sill='carbon', under='under', grille='gloss', duct='gloss', plate='gloss', diff='carbon'))
WHEEL = dict(style='y7', Rw=WR, Rr=.266, Tw=TW, disc=.198)
PAINT = (.62, .085, .004)
FINISH = 'metallic'
SOCKETS = dict(Spoiler=(-2.28, 0, .93), FrontBumper=(2.05, 0, .35), RearBumper=(-2.36, 0, .45), Splitter=(2.05, 0, .108), SkirtL=(0, .94, .112), SkirtR=(0, -.94, .112), Diffuser=(-2.12, 0, .20), Bonnet=(1.45, 0, .70), EngineCover=(-1.2, 0, .93), Roof=(-.1, 0, 1.17), MirrorL=(.585, 1.0, .935), MirrorR=(.585, -1.0, .935), ExhaustL=(-2.392, .105, .655), ExhaustR=(-2.392, -.105, .655), PlateRear=(-2.37, 0, .455), PlateFront=(2.12, 0, .30), HeadlampL=(1.95, .69, .54), HeadlampR=(1.95, -.69, .54))
