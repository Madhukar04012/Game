"""Taiga Trekker: off-road SUV. Upright cabin, flat bonnet, squared wheel arches in black cladding, skid plates, roof rack, spare wheel on the tailgate."""
from core import *
from detail import *
ID = 'TaigaTrekker'
FA, RA, TR, WR, TW = 1.425, -1.425, .83, .38, .211          # from cars_full.json, not changed
NOSE, TAIL, HW, H = 2.361, -2.439, .96, 1.85
AR, FL = .435, .505                                         # arch opening and outer edge of its cladding

top = Sp((2.4, 1.035), (2.15, 1.085), (1.6, 1.118), (1.0, 1.135), (.5, 1.14), (-1, 1.14), (-2.4, 1.135))
plan_w = Sp((2.3, .835), (2.05, .872), (1.7, .888), (1.0, .892), (0, .892), (-1.5, .890), (-2.05, .880), (-2.33, .862))
nose_z = Sp((.28, 2.20), (.38, 2.325), (.48, 2.361), (.62, 2.355), (.70, 2.312), (.76, 2.292), (.90, 2.282), (1.0, 2.262), (1.12, 2.19))
tail_z = Sp((.28, -2.16), (.40, -2.315), (.50, -2.345), (.62, -2.340), (.69, -2.295), (.76, -2.278), (1.0, -2.272), (1.2, -2.265))
BELT = 1.12
def sq(P, a): return ((np.abs(P[:, 0]-a)**3+np.abs(P[:, 2]-WR)**3)+1e-9)**(1/3)                       # squared-off arch

def tub(P):
    x, y, z = P[:, 0], np.abs(P[:, 1]), P[:, 2]; hood = step(.70, 1.0, x)*step(2.35, 2.0, x)
    t = top(x)-.018*(y/.9)**2+hood*(.026*step(.50, .40, y)-.006)+hood*.020*step(.66, .74, y)                    # raised centre panel and raised fender edges
    s = plan_w(x)-sabs(z-.985, .012)*np.where(z > .985, .22, .035)-.016*bell(z, .62, .10)*step(1.0, .8, x)*step(-.95, -.8, x)
    f = nose_z(z)-.075*(y/.8)**2-.12*(y/.9)**6; r = tail_z(z)+.030*(y/.8)**2+.09*(y/.9)**7; b = .272+.09*step(1.75, 2.35, x)+.09*step(-1.75, -2.33, x)
    g = rmax(y-s, z-t, .045); g = rmax(g, x-f, .05); g = rmax(g, r-x, .045); g = rmax(g, b-z, .025)
    for a in (FA, RA): g = rmin(g, rmax(rmax(sq(P, a)-FL, y-.957, .022), np.maximum(b-z, .60-y), .02), .012)      # cladding lip stands out from the body
    return g
def cab_side(x, z): return .845-.155*(z-BELT)-.10*np.maximum(z-1.60, 0)-.012*step(-1.4, -2.2, x)
def screen_x(y, z): return .775-.60*(z-BELT)-.11*y*y
def rear_x(y, z): return -2.235+.085*(z-BELT)+.05*(y/.8)**4
def cabin(P):
    x, y, z = P[:, 0], np.abs(P[:, 1]), P[:, 2]; t = 1.752-.030*(y/.75)**2-.028*((x+.75)/1.2)**2
    g = rmax(y-cab_side(x, z), z-t, .065); g = rmax(g, (x-screen_x(y, z))*.86, .045); return rmax(rmax(g, rear_x(y, z)-x, .05), .95-z, .02)
def body(P): return smin(tub(P), cabin(P), .030)
BOX = ((-2.42, 0, .2), (2.44, 1.02, 1.82))

# ---------- details ----------
W1 = outline((.655, 1.168, .02), (.365, 1.645, .05), (-.215, 1.645, .02), (-.215, 1.168, .02)); W2 = outline((-.305, 1.168, .02), (-.305, 1.645, .02), (-1.115, 1.645, .02), (-1.115, 1.168, .03)); W3 = outline((-1.215, 1.168, .03), (-1.215, 1.645, .02), (-2.04, 1.645, .06), (-2.10, 1.168, .05))
WS = outline((-.715, 1.180), (.715, 1.180), (.655, 1.672), (-.655, 1.672), r=.04); RS = outline((-.665, 1.205), (.665, 1.205), (.625, 1.630), (-.625, 1.630), r=.05)
LAMP_F = outline((.515, .805), (.790, .805), (.800, .965), (.515, .965), r=.028)
GRILLE = outline((-.485, .805), (.485, .805), (.485, .965), (-.485, .965), r=.022)
LOWER = outline((-.50, .480), (.50, .480), (.44, .610), (-.44, .610), r=.025)
FOG = outline((.60, .490), (.765, .490), (.765, .600), (.62, .600), r=.018)
LAMP_R = outline((.690, .770), (.812, .770), (.812, 1.085), (.690, 1.085), r=.022)
PLATE = outline((-.275, .480), (.275, .480), (.275, .605), (-.275, .605), r=.012)
D1 = outline((.700, 1.9), (.715, 1.10, .05), (.735, .560, .04), (-.262, .560, .03), (-.262, 1.9)); D2 = outline((-.262, 1.9), (-.262, .560, .03), (-.800, .560, .05), (-.935, .830, .12), (-1.165, 1.06, .05), (-1.165, 1.9))
HOOD = outline((.835, -.1), (.835, .760, .03), (2.215, .735, .04), (2.235, -.1)); GATE = outline((-.1, .715), (.672, .715, .03), (.672, 1.9), (-.1, 1.9))
CLAD = lambda P: P[:, 2]-.475-.245*step(1.885, 1.925, P[:, 0])-.225*step(-1.885, -1.925, P[:, 0])
FLARE = lambda P: np.minimum(sq(P, FA), sq(P, RA))-FL-.014

def build(b):
    q = b.lod; b.skin((4600, 1300, 700, 270, 50)[q], .0135); k = b.k; b.h *= 2;                # flat panels need few triangles
    for a in (FA, RA): b.region(lambda P, a=a: sq(P, a)-AR, 'arch', lambda c, k: (c[:, 1] > .5) & (c[:, 2] < .90))
    W = b.rim_edges('arch'); up = W[(k.V[W][:, :, 2] > .285).all(1) & (np.abs(np.minimum(sq(k.V[W].reshape(-1, 3), FA), sq(k.V[W].reshape(-1, 3), RA)).reshape(-1, 2)-AR) < .006).all(1)]
    b.walls(up, lambda P: np.stack([P[:, 0], 0*P[:, 1]+.56, P[:, 2]], 1), 'under'); k.drop('arch')
    for a in (FA, RA): m = (24, 14, 10, 8, 6)[q]; t = np.linspace(0, 2*np.pi, m+1); c, s = np.cos(t), np.sin(t); r = AR/(np.abs(c)**3+np.abs(s)**3)**(1/3); V = np.stack([a+r*c, 0*t+.575, np.maximum(WR+r*s, .27)], 1); V = np.concatenate([[[a, .575, WR]], V]); i = np.arange(1, m+1); b.add(V, np.stack([0*i, i+1, i], 1), np.tile([0, 1., 0], (m+2, 1)), 'under')
    fr = lambda c, k: c[:, 0] > 1.9; rr = lambda c, k: c[:, 0] < -2.0
    for w in (W1, W2, W3): b.region(side(w), 'sglass', lambda c, k: (c[:, 1] > .6) & (c[:, 2] > 1.14), border=.014, border_name='frit')          # one at a time, or long triangles jump the pillars
    b.region(front(WS), 'wglass', lambda c, k: (c[:, 2] > 1.14) & (c[:, 0] > .2), border=.026, border_name='frit'); b.region(front(RS), 'rglass', lambda c, k: (c[:, 2] > 1.16) & (c[:, 0] < -2), border=.024, border_name='frit')
    if q < 4: b.region(FLARE, 'flare', lambda c, k: c[:, 1] > .80)
    b.region(CLAD, 'clad', h=.2 if q < 2 else .5)
    if q == 4: b.finish(dict(sglass='gloss', wglass='gloss', rglass='gloss', frit='gloss', flare='plastic', clad='plastic')); return
    b.region(front(LAMP_F), 'lampf', fr, border=.007, border_name='edge'); b.region(front(GRILLE), 'grille', fr, border=.009, border_name='edge'); b.region(front(LAMP_R), 'lampr', rr, border=.007, border_name='edge')
    if q < 3: b.region(front(LOWER), 'lower', fr, only=('skin', 'clad')); b.region(front(FOG), 'fog', fr, only=('skin', 'clad')); b.region(front(PLATE), 'plate', rr, only=('skin', 'clad'))
    b.h = min(b.h, .11 if q == 0 else .3); b.gap(side(D1), lambda c, k: (c[:, 1] > .6) & (c[:, 2] < 1.69)); b.gap(side(D2), lambda c, k: (c[:, 1] > .6) & (c[:, 2] < 1.69) & (c[:, 0] < -.275)); b.gap(plan(HOOD), lambda c, k: (c[:, 2] > 1.0) & (c[:, 0] > .75)); b.gap(front(GATE), lambda c, k: (c[:, 0] < -2.1) & (c[:, 2] < 1.70)); b.gap(lambda P: sd(outline((-1.40, 1.035), (-1.56, 1.035), (-1.56, .905), (-1.40, .905), r=.03), P[:, 0], P[:, 2]), lambda c, k: c[:, 1] > .7)
    n = (20, 10, 6)[q] if q < 3 else 6
    if q < 3:
        # front: square lamps, two projectors, corner brackets of light, amber bar; mesh grille with the name across it
        b.recess('lampf', (-1, 0, 0), .065, 'gloss', 'gloss', shrink=.96, cover='cover')
        for y in (.600, .705):
            p = b.at(y, .885)+[-.045, 0, 0]; R = basis((1, 0, 0)); b.add(*place(lathe([(0, .016), (.015, .013), (.024, .005), (.028, -.004)], n), p, R), 'white', 'low' if y < .65 else 'high'); b.add(*place(lathe([(.028, -.004), (.029, .006), (.029, .006), (.035, .006), (.035, .006), (.038, -.02)], n), p, R), 'silver')
        fx = lambda y, z, o: np.array([b.at(y, z)[0]+o, y, z])
        for L in ([(.532, .862), (.532, .826), (.590, .826)], [(.715, .946), (.780, .946), (.780, .905)], [(.532, .905), (.532, .946), (.590, .946)], [(.715, .826), (.778, .826), (.778, .862)]): b.add(*blade([fx(y, z, -.016) for y, z in L], .006, .006, up=(1, 0, 0)), 'white', 'drl')
        b.add(*blade([fx(y, .826, -.02) for y in (.610, .65, .695)], .005, .006), 'amber', 'ind')
        b.recess('grille', (-1, 0, 0), .060, 'gloss', 'mesh')
        for z in (.838, .932): b.add(*blade([b.at(y, z)+[-.022, 0, 0] for y in np.linspace(-.475, .475, (9, 5, 3)[q])], .014, .0085), 'metal', both=False)
        p = np.array([b.at(0, .885)[0]-.018, 0, .885]); R = basis((1, 0, 0)); text(b, 'TAIGA', .062, p, R, 'chrome', .012); b.recess('lower', (-1, 0, 0), .07, 'plastic', 'mesh'); b.recess('fog', (-1, 0, 0), .035, 'plastic', 'gloss')
        for y in (.685,): p = b.at(y, .545)+[-.030, 0, 0]; b.add(*place(lathe([(0, .010), (.020, .008), (.030, 0), (.030, 0), (.036, .004), (.040, -.01)], n), p, basis((1, 0, 0))), 'white', 'low')
        for y in (.545,): b.add(*tube([(2.30, y-.028, .430), (2.385, y-.026, .425), (2.402, y, .423), (2.385, y+.026, .425), (2.30, y+.028, .430)], .009, (7, 5, 4)[q]), 'accent')                                                                  # recovery loops
    # skid plates front and rear, side steps, rack
    b.solid(box((2.19, 0, .385), (.20, .36, .012), .008, rot('y', -32)), (1.98, 0, .24), (2.40, .40, .53), .012, 160, 'silver', half=True); b.solid(box((-2.20, 0, .375), (.16, .34, .012), .008, rot('y', 32)), (-2.38, 0, .25), (-2.02, .38, .50), .012, 120, 'silver', half=True)
    b.solid(box((0, .895, .345), (.80, .052, .020), .014), (-.84, .82, .31), (.84, .97, .38), .014, 110, 'plastic')
    if q < 3:
        for x in (-.5, 0, .5): b.solid(box((x, .80, .34), (.03, .08, .012), .004), (x-.05, .70, .31), (x+.05, .90, .37), .011, 24, 'metal')
        for x in np.linspace(-.66, .66, 9) if q == 0 else (): b.add(*blade([(x, .865, .367), (x, .930, .367)], .016, .003), 'metal')
    rs = (6, 5, 4)[q] if q < 3 else 4; rail = [(.18, .620, 1.735), (.10, .625, 1.812), (0, .627, 1.826), (-.95, .630, 1.834), (-1.90, .627, 1.822), (-1.98, .625, 1.808), (-2.06, .620, 1.715)]; b.add(*tube(rail, .0155, rs), 'plastic')
    for x in (np.linspace(-.12, -1.84, (7, 7, 4)[q]) if q < 3 else (-.2, -1.8)): b.add(*blade([(x, -.625, 1.822), (x, .625, 1.822)], .022, .009), 'metal', both=False)
    if q < 3:
        for x in (-.65, -1.30): b.add(*tube([(x, .628, 1.825), (x, .622, 1.715)], .013, rs), 'plastic')
        b.solid(box((.245, 0, 1.775), (.030, .46, .026), .012), (.20, 0, 1.735), (.29, .49, 1.81), .010, 160, 'gloss', half=True)                                                                                                       # light bar
        for y in np.linspace(.055, .41, 4): V = np.array([[.2765, y-.042, 1.760], [.2765, y+.042, 1.760], [.2765, y+.042, 1.791], [.2765, y-.042, 1.791]]); b.add(V, orient(V, np.array([[0, 1, 2], [0, 2, 3]]), (1, 0, 0)), np.tile([1., 0, 0], (4, 1)), 'white', 'high')
        for y in (.44,): b.add(*tube([(.245, y, 1.765), (.225, y, 1.715)], .010, 4), 'metal')
        # rear: tall lamps with a light frame, separate brake, indicator and reverse blocks; spare wheel, handle, hinges
        b.recess('lampr', (1, 0, 0), .035, 'gloss', 'gloss'); rx = lambda y, z, o: np.array([b.at(y, z, 'rear')[0]+o, y, z])
        b.add(*tube([rx(y, z, .004) for y, z in ((.704, .784), (.798, .784), (.798, 1.071), (.704, 1.071))], .0085, (6, 5, 4)[q], closed_=True), 'red', 'tail')
        for z0, z1, m, lam in ((.955, 1.050, 'red', 'brake'), (.885, .940, 'amber', 'ind'), (.806, .870, 'white', 'reverse')): b.add(*blade([rx(y, (z0+z1)/2, .010) for y in (.720, .751, .782)], .012, (z1-z0)/2), m, lam)
    sc = np.array([-2.300, 0, .992]); b.add(*place(lathe([(0, .139), (.150, .139), (.150, .139), (.165, .130), (.300, .130), (.345, .112), (.362, .080), (.362, -.030), (.340, -.045)], (32, 18, 12, 8)[q]), sc, basis((-1, 0, 0))), 'plastic', both=False)
    if q < 3:
        b.add(*place(lathe([(.205, .131), (.205, .136), (.205, .136), (.285, .136), (.285, .136), (.285, .131)], (32, 18, 12)[q]), sc, basis((-1, 0, 0))), 'paint', both=False); text(b, 'TREKKER', .050, sc+[-.1395, 0, 0], basis((-1, 0, 0)), 'chrome', .004)
        b.recess('plate', (1, 0, 0), .020, 'plastic', 'plastic'); p = b.at(0, .543, 'rear')+[.014, 0, 0]; R = basis((-1, 0, 0)); b.add(*quad(p, R, .250, .052), 'plate', both=False); text(b, 'APX 703', .062, p+R[2]*.002, R, 'ink', .001)
        b.solid(box((-2.283, .515, .990), (.014, .070, .018), .008), (-2.31, .43, .96), (-2.25, .60, 1.02), .006, 70, 'gloss', both=False)
        for z in (.80, 1.06): b.solid(box((-2.285, -.645, z), (.018, .050, .022), .008), (-2.32, -.71, z-.03), (-2.25, -.58, z+.03), .007, 50, 'plastic', both=False)
        b.add(*blade([b.at(y, .640, 'rear')+b.n_at(b.at(y, .640, 'rear'))*.004 for y in np.linspace(.60, .78, 9)], .005, .013), 'red'); b.solid(lambda P: rmax(rmax(np.abs(P[:, 0]+2.215)-.085, np.abs(P[:, 2]-1.712-.10*(P[:, 0]+2.2))-.014, .010), np.abs(P[:, 1])-.60, .03), (-2.32, 0, 1.67), (-2.11, .63, 1.75), .010, 200, 'paint', half=True)
        b.add(*blade([(-2.301, y, 1.703) for y in np.linspace(-.17, .17, 5)], .004, .007), 'red', 'brake', both=False); b.add(*place(lathe([(0, -.12), (.030, -.12), (.030, -.12), (.031, 0), (.036, 0), (.037, -.12)], (18, 10, 6)[q]), np.array([-2.250, -.60, .350]), basis((-1, 0, -.1))), 'rimlip', both=False)
        # squared mirrors, strap handles, wipers, bonnet latches
        mir = lambda P: smin(rmax(box((.612, 1.000, 1.245), (.058, .098, .092), .034)(P), (P[:, 0]-.600)*-1-.040+.12*(P[:, 1]-1.0), .006), capsule((.63, .82, 1.150), (.61, .955, 1.185), .020)(P), .03); b.solid(mir, (.48, .78, 1.10), (.72, 1.13, 1.37), .0085, 520, 'plastic'); V = np.array([[.5575+.12*(y-1.0), y, z] for y, z in oval(1.0, 1.245, .086, .079, 18)]); V = np.concatenate([[V.mean(0)], V]); i = np.arange(1, 19); F = np.stack([0*i, i, i % 18+1], 1); m = np.array([-1, .12, 0])/1.0072; b.add(V, orient(V, F, m), np.tile(m, (19, 1)), 'mirror'); b.add(*tube([(.665, 1.04, 1.235), (.645, 1.090, 1.235)], .005, 5), 'amber', 'ind')
        for x in (-.05, -.93): p = [b.at(u, 1.035, 'side')+[0, o, 0] for u, o in ((x, .002), (x-.02, .030), (x-.15, .030), (x-.17, .002))]; b.add(*blade(p, .009, .013), 'plastic')
        for y0, y1 in ((-.04, .60), (-.64, -.10)): b.add(*blade([hit(b.f, (2, y, 1.195+.03*abs(y-y0)), (-1, 0, 0), 2)+[.008, 0, .004] for y in np.linspace(y0, y1, 7)], .006, .009), 'plastic', both=False)
        b.solid(box((2.10, .62, 1.098), (.045, .012, .016), .006), (2.04, .60, 1.06), (2.16, .64, 1.13), .006, 50, 'plastic')
        V = np.array([[-2.22, -.80, .845], [-1.40, -.80, .845], [-1.40, .80, .845], [-2.22, .80, .845]]); b.add(V, orient(V, np.array([[0, 1, 2], [0, 2, 3]]), (0, 0, 1)), np.tile([0, 0, 1.], (4, 1)), 'cloth', both=False)                                          # load floor
    interior(b, seat_x=-.14, floor=.52, belt=1.10, dash_x=.55, back=-1.42, width=.78, style='offroad', rear_seats=True); liner(b, z0=1.15)
    k.L[k.on('clad') & (k.fnormal()[:, 2] < -.75)] = k.lab('under')
    b.finish(dict(sglass='glass', wglass='glass', rglass='rglass', frit='gloss', gap='gap', lampf='white', lampr='red', edge='gloss', flare='plastic', clad='plastic', under='under', grille='gloss', lower='gap', fog='gloss', plate='plastic'))
WHEEL = dict(style='offroad', Rw=WR, Rr=.232, Tw=TW, disc=.168, rim='metal', offroad=True)
PAINT = (.030, .075, .032)
FINISH = 'satin'
SOCKETS = dict(FrontBumper=(2.30, 0, .50), RearBumper=(-2.30, 0, .50), Skid=(2.19, 0, .385), StepL=(0, .895, .345), StepR=(0, -.895, .345), Bonnet=(1.5, 0, 1.13), Roof=(-.9, 0, 1.75), Rack=(-.95, 0, 1.835), Spare=(-2.30, 0, .992), MirrorL=(.60, 1.0, 1.245), MirrorR=(.60, -1.0, 1.245), ExhaustR=(-2.335, -.60, .395), PlateRear=(-2.33, 0, .543), PlateFront=(2.36, 0, .55), HeadlampL=(2.25, .65, .885), HeadlampR=(2.25, -.65, .885))
