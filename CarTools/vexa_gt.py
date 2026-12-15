"""Vexa GT: front-engine coupe. Long sculpted bonnet, cabin set back, fastback into a ducktail, strong rear haunches."""
from core import *
from detail import *
ID = 'VexaGT'
FA, RA, TR, WR, TW = 1.35, -1.35, .822, .34, .256          # axles, half track, wheel radius, tyre width: from cars_full.json, not changed
NOSE, TAIL, HW, H = 2.228, -2.422, .975, 1.25
AR = .372                                                   # wheel arch opening radius

top = Sp((2.3, .585), (2.1, .668), (1.8, .745), (1.35, .822), (.9, .878), (.5, .918), (0, .925), (-.6, .92), (-1.2, .925), (-1.7, .935), (-2.1, .942), (-2.35, .957), (-2.45, .965))
plan_w = Sp((2.2, .80), (1.9, .905), (1.6, .948), (1.35, .957), (1.0, .943), (.5, .917), (0, .912), (-.5, .925), (-.95, .957), (-1.35, .975), (-1.75, .962), (-2.1, .925), (-2.42, .872))
fender_h = Sp((2.3, .0), (1.95, .035), (1.45, .058), (1.0, .046), (.5, .012), (.1, 0), (-.5, .012), (-1.0, .058), (-1.4, .072), (-1.8, .045), (-2.2, .012), (-2.45, 0))
fender_y = Sp((2.2, .66), (1.5, .76), (.6, .78), (-.5, .82), (-1.4, .82), (-2.3, .76))
crease_z = Sp((2.1, .60), (1.35, .665), (.6, .655), (0, .665), (-.8, .715), (-1.35, .765), (-2.0, .80), (-2.4, .82))
nose_z = Sp((.05, 2.10), (.12, 2.17), (.22, 2.215), (.35, 2.226), (.46, 2.222), (.56, 2.195), (.66, 2.13), (.8, 1.98))
tail_z = Sp((.1, -2.20), (.2, -2.29), (.32, -2.375), (.44, -2.405), (.54, -2.395), (.62, -2.372), (.74, -2.366), (.84, -2.385), (.92, -2.430), (1.0, -2.47))
roof = Sp((1.0, .70), (.62, .915), (.30, 1.075), (.02, 1.185), (-.28, 1.241), (-.55, 1.25), (-.85, 1.237), (-1.2, 1.188), (-1.6, 1.10), (-2.0, .980), (-2.3, .885), (-2.6, .78))
glass_w = Sp((.9, .74), (.5, .79), (0, .815), (-.5, .812), (-.9, .785), (-1.3, .72), (-1.7, .625), (-2.1, .53), (-2.4, .46))

def tub(P):
    x, y, z = P[:, 0], np.abs(P[:, 1]), P[:, 2]
    bonnet = step(.35, .9, x)*step(2.25, 1.9, x)
    t = top(x)-.030*(y/.9)**2*(1+.8*step(-1.2, -2.2, x))+fender_h(x)*bell(y, fender_y(x), .17)+bonnet*(.020*step(.46, .30, y)-.004)          # raised centre of the bonnet between the fenders
    c = crease_z(x); w = plan_w(x); d = z-c
    s = w-.26*np.maximum(d, 0)**2*4*.6
    door = step(1.05, .55, x)*step(-1.05, -.45, x); low = np.maximum(c-z, 0); s = s-sabs(d, .012)*np.where(d > 0, .17, .05+.12*door)       # crease: the panel turns in above and below it
    s = s-door*(.026*bell(z, .44, .12))+door*.050*bell(z, .18, .08)                         # carved door, sill kicks out
    for a in (FA, RA): r = np.hypot(x-a, z-WR); s = s+.010*bell(r, AR+.005, .035)                       # rolled arch lip
    f = nose_z(z)-.085*(y/.8)**2-.24*(np.maximum(y, 0)/.92)**5
    r = tail_z(z)+.055*(y/.8)**2+.16*(y/.92)**5
    b = .115+.02*step(1.9, 1.5, x)+.17*step(-1.75, -2.4, x)
    g = rmax(y-s, z-t, .055+.05*step(1.5, 2.1, x)+.03*step(-1.0, 0, x)*step(1.0, .2, x))
    g = rmax(g, x-f, .075); g = rmax(g, r-x, .028)
    return rmax(g, b-z, .03)

def cabin(P):
    x, y, z = P[:, 0], np.abs(P[:, 1]), P[:, 2]
    xs = x+.30*y*y*np.tanh((x+.45)/.35)
    t = roof(xs)-.075*y*y-.10*y**4
    dz = z-.90; s = glass_w(x)-.40*dz-.62*np.maximum(dz, 0)**2
    return rmax(rmax(rmax(y-s, z-t, .075), .70-z, .02), -2.16-x, .05)

def body(P):
    x = P[:, 0]; k = .035+.16*step(-.95, -1.7, x)
    return smin(tub(P), cabin(P), k)

BOX = ((-2.50, 0, .05), (2.30, 1.05, 1.32))

# ---------- details ----------
def cab_side(x, z): d = z-.90; return glass_w(x)-.40*d-.62*np.maximum(d, 0)**2
def xs_(P): return P[:, 0]+.30*P[:, 1]**2*np.tanh((P[:, 0]+.45)/.35)
def wscreen(P): xs = xs_(P); return rmax(rmax(xs-.585, .015-xs, .04), np.abs(P[:, 1])-cab_side(P[:, 0], P[:, 2])+.062, .05)
def rscreen(P): xs = xs_(P); return rmax(rmax(xs+.93, -1.86-xs, .05), np.abs(P[:, 1])-cab_side(P[:, 0], P[:, 2])+.075, .07)
WIN = outline((.47, .962, .02), (.24, 1.062), (.02, 1.137, .1), (-.24, 1.178, .1), (-.58, 1.186, .15), (-.92, 1.152, .1), (-1.20, 1.088, .05), (-1.36, 1.032, .02), (-1.10, .995, .08), (-.62, .974, .1), (-.10, .962, .1), r=.05)
LAMP_F = outline((.40, .560, .010), (.60, .562, .05), (.80, .602, .05), (.915, .690, .012), (.800, .683, .05), (.60, .633, .05), (.43, .603, .010))
GRILLE = outline((-.50, .225), (.50, .225), (.43, .455), (-.43, .455), r=.035)
DUCT = outline((.60, .225), (.845, .225), (.845, .44), (.79, .45), (.665, .33), r=.022)
BAND = outline((-1.2, .735), (1.2, .735), (1.2, .850), (-1.2, .850), r=.01)
PLATE = outline((-.285, .435), (.285, .435), (.265, .585), (-.265, .585), r=.02)
DIFF = outline((-.70, .02), (.70, .02), (.64, .335), (-.64, .335), r=.04)
SLIT = outline((.80, .28), (.848, .28), (.858, .52), (.835, .52), r=.012)
VENT = outline((.865, .625), (.765, .625), (.665, .425), (.735, .400), r=.018)
DOOR = outline((.635, 1.05), (.690, .80, .2), (.655, .235, .04), (-.560, .235, .10), (-.700, .55, .25), (-.735, 1.05))
HOOD = outline((.50, -.1), (.46, .700, .03), (1.45, .640, .4), (1.95, .56, .2), (2.6, .50), (2.6, -.1))
HATCH = outline((-.885, -.1), (-.86, .52, .06), (-1.5, .555, .3), (-2.0, .60, .2), (-2.33, .665, .04), (-2.47, .665), (-2.47, -.1))
FBUMP = outline((1.60, -.1), (1.655, .55, .02), (1.80, .645, .05), (2.7, .645), (2.7, -.1)); RBUMP = outline((-1.60, -.1), (-1.695, .60, .02), (-1.95, .700, .05), (-2.8, .700), (-2.8, -.1))

def build(b):
    q = b.lod; b.skin((5600, 2600, 1300, 420, 110)[q], .013); k = b.k
    for a in (FA, RA): b.region(lambda P, a=a: np.hypot(P[:, 0]-a, P[:, 2]-WR)-AR, 'arch', lambda c, k: (c[:, 1] > .5) & (c[:, 2] < .78))
    W = b.rim_edges('arch'); up = W[(k.V[W][:, :, 2] > .12).all(1) & (np.abs(np.hypot(np.abs(k.V[W][:, :, 0])-FA, k.V[W][:, :, 2]-WR)-AR) < .004).all(1)]
    b.walls(up, lambda P: np.stack([P[:, 0], 0*P[:, 1]+.52, P[:, 2]], 1), 'under'); k.drop('arch')
    for a in (FA, RA): t = np.linspace(0, 2*np.pi, 25); V = np.stack([a+AR*np.cos(t), 0*t+.535, np.maximum(WR+AR*np.sin(t), .12)], 1); V = np.concatenate([[[a, .535, WR]], V]); i = np.arange(1, 25); b.add(V, np.stack([0*i, i+1, i], 1), np.tile([0, 1., 0], (26, 1)), 'under')
    b.region(side(WIN), 'sglass', lambda c, k: (c[:, 1] > .4) & (c[:, 2] > .9), border=.016, border_name='frit'); b.region(wscreen, 'wglass', lambda c, k: (c[:, 2] > .86) & (c[:, 0] > -.3), border=.028, border_name='frit'); b.region(rscreen, 'rglass', lambda c, k: (c[:, 2] > .86) & (c[:, 0] < -.5), border=.030, border_name='frit')
    if q == 4: b.finish(dict(sglass='gloss', wglass='gloss', rglass='gloss', frit='gloss')); return
    fr = lambda c, k: c[:, 0] > 1.5; rr = lambda c, k: c[:, 0] < -1.95
    b.region(front(LAMP_F), 'lampf', fr, border=.006, border_name='lampf_edge'); b.region(front(BAND), 'band', rr, border=.007, border_name='band_edge')
    lowz = lambda P: P[:, 2]-.178-.02*step(1.6, 2.1, P[:, 0]); 
    if q < 3:
        b.region(front(GRILLE), 'grille', fr, border=.010, border_name='gedge'); b.region(front(DUCT), 'duct', fr, border=.006, border_name='gedge'); b.region(front(PLATE), 'plate', rr); b.region(front(DIFF), 'diff', rr); b.region(front(SLIT), 'slit', rr, h=.022, border=.005, border_name='gedge')
        b.region(side(VENT), 'vent', lambda c, k: c[:, 1] > .7, border=.005, border_name='gedge')
    b.region(lowz, 'sill', h=.2)
    b.gap(side(DOOR), lambda c, k: (c[:, 1] > .6) & (c[:, 2] < 1.0)); b.gap(plan(HOOD), lambda c, k: (c[:, 2] > .648) & (c[:, 0] > .3)); b.gap(plan(HATCH), lambda c, k: (c[:, 2] > .86) & (c[:, 0] < -.7))
    b.gap(side(FBUMP), lambda c, k: c[:, 0] > 1.5); b.gap(side(RBUMP), lambda c, k: (c[:, 0] < -1.5) & (c[:, 1] > .5)); b.gap(lambda P: np.hypot(P[:, 0]+1.47, P[:, 2]-.835)-.062, lambda c, k: c[:, 1] > .7)
    # front: lamp bowl with two projectors, a light blade, an indicator strip and a clear cover
    if q < 3:
        r = b.recess('lampf', (-1, -.15, -.12), .075, 'gloss', 'gloss', shrink=.95, cover='cover')
        dep = np.array([-1, -.15, -.12]); dep /= np.linalg.norm(dep)
        for y, z in ((.585, .601), (.700, .622)):
            p = b.at(y, z)+dep*.052; R = basis((1, .12, .03)); b.add(*place(lathe([(0, .012), (.012, .010), (.019, .004), (.0215, -.004)], (20, 10, 6)[q]), p, R), 'white', 'low'); b.add(*place(lathe([(.0215, -.004), (.0225, .004), (.0225, .004), (.0265, .004), (.0265, .004), (.0285, -.02)], (20, 10, 6)[q]), p, R), 'silver')
        t = np.linspace(0, 1, (18, 9, 5)[q]); Y = .435+.435*t; Z = .5725+.0*t+.018*t+.078*t**2.4; b.add(*tube([b.at(y, z)+dep*.016 for y, z in zip(Y, Z)], .0048, 6), 'white', 'drl'); Y = .77+.095*t; Z = .640+.040*t; b.add(*tube([b.at(y, z)+dep*.03 for y, z in zip(Y, Z)], .0045, 5), 'amber', 'ind')
        for y in (.49, .52): b.solid(box(b.at(y, .588)+dep*.04, (.004, .0035, .012), .002), b.at(y, .588)+dep*.04-.02, b.at(y, .588)+dep*.04+.02, .003, 24, 'silver')
        b.recess('grille', (-1, 0, 0), .085, 'gloss', 'mesh'); b.recess('duct', (-1, -.1, 0), .10, 'gloss', 'mesh'); b.recess('slit', (1, -.1, 0), .05, 'gloss', 'gap'); b.recess('vent', (0, -1, 0), .05, 'gloss', 'gap')
        for z in (.300, .375): b.add(*blade([b.at(y, z)+[-.035, 0, 0] for y in np.linspace(-.46+.2*(z-.225), .46-.2*(z-.225), 13)], .022, .0055), 'gloss', both=False)                         # grille blades
        for z in (.30, .36): b.add(*blade([b.at(y, z)+[-.04, 0, 0] for y in np.linspace(.62+.55*(z-.24), .84, 5)], .018, .004), 'gloss')
        b.solid(shield((b.at(0, .535)+[.002, 0, 0]), basis(b.n_at(b.at(0, .535))), .030, .038), b.at(0, .535)-.05, b.at(0, .535)+.05, .0032, 320, 'chrome', both=False)
    # splitter, side blades
    def lip(P, out, z, lo): return rmax(rmax(tub(np.stack([P[:, 0], P[:, 1], 0*P[:, 2]+.21], 1))-out, np.abs(P[:, 2]-z)-.0065, .006), lo(P), .004)
    b.solid(lambda P: lip(P, .030, .113, lambda P: 1.64-P[:, 0]), (1.6, 0, .09), (2.35, 1.05, .14), .011, 620, 'carbon', half=True)
    b.solid(lambda P: lip(P, .026, .118, lambda P: np.maximum(np.abs(P[:, 0])-.93, .70-P[:, 1])), (-.97, .66, .09), (.97, 1.05, .15), .011, 260, 'carbon')
    # rear: black band with three slanted light blocks a side, light line between them, plate pocket, diffuser, quad pipes
    if q < 3:
        c = b.recess('band', (1, 0, 0), .040, 'gloss', 'gloss'); dx = np.array([.012, 0, 0])
        for y0, y1, lam in ((.30, .47, 'tail'), (.49, .66, 'brake'), (.68, .872, 'tail')): b.add(*lamp_block(b, y0, y1, .758, .827, .020, .012, .030, (7, 4, 2)[q]), 'red', lam)
        for y0, y1 in ((.318, .452), (.508, .642), (.698, .853)): b.add(*lamp_block(b, y0+.004, y1+.004, .785, .800, .020, .0085, .010, (7, 4, 2)[q]), 'white' if y0 < .4 else 'amber' if y0 > .6 else 'red', 'reverse' if y0 < .4 else 'ind' if y0 > .6 else 'brake')
        b.add(*tube([b.at(y, .792, 'rear')+[.022, 0, 0] for y in np.linspace(-.28, .28, 13)], .004, 5), 'red', 'tail', both=False)
        b.recess('plate', (1, 0, 0), .022, 'gloss', 'gloss'); p = b.at(0, .505, 'rear')+[.016, 0, 0]; R = basis(b.n_at(b.at(0, .505, 'rear'))*[1, 0, 1]); b.add(*quad(p, R, .250, .052), 'plate', both=False); text(b, 'APX 701', .062, p+R[2]*.002, R, 'ink', .001)
        for y in (-.1, .1): b.solid(box(b.at(y, .574, 'rear')+[.010, 0, 0], (.012, .022, .006), .003), b.at(y, .574, 'rear')-.04, b.at(y, .574, 'rear')+.04, .004, 30, 'white', 'reverse', both=False)
        b.recess('diff', (1, 0, .10), .16, 'carbon', 'carbon')
        for y in (0, .16, .32): b.solid(box((-2.15, y, .205), (.15, .0055, .080), .003, rot('y', 14)), (-2.34, y-.02, .08), (-1.96, y+.02, .33), .008, 60, 'carbon', both=y > 0)
        for y in (.455, .565): b.add(*place(lathe([(.0, -.15), (.037, -.15), (.037, -.15), (.039, -.006), (.041, 0), (.0445, 0), (.047, -.006), (.047, -.15)], (28, 14, 8)[q]), np.array([-2.318, y, .262]), basis((-1, 0, .03))), 'rimlip'); b.add(*disc_((-2.215, y, .262), (-1, 0, 0), .037, 14), 'gap')
        b.add(*blade([b.at(y, .405, 'rear')+[-.001, 0, 0] for y in np.linspace(.56, .74, 6)], .003, .013), 'red'); b.at
        b.add(*tube([np.array([hit(b.f, (-3.3, y, .917), (1, 0, 0))[0]-.0005, y, .917]) for y in np.linspace(-.22, .22, 9)], .0045, 5), 'red', 'brake', both=False)                                                # high brake light in the deck edge
        p = b.at(0, .655, 'rear'); R = basis(b.n_at(p)); text(b, 'VEXA GT', .052, p, R, 'chrome')
        # mirrors, handles, wipers, antenna fin, cap badge
        mir = lambda P: smin(rmax(ell(P, (.335, .985, .985), (.095, .115, .068)), (P[:, 0]-.335)*-1-.048+.15*(P[:, 1]-.985), .006), capsule((.38, .80, .925), (.36, .93, .965), .013)(P), .03); b.solid(mir, (.2, .76, .88), (.47, 1.12, 1.07), .0075, 620, 'paint'); V = np.array([[.285+.15*(y-.985), y, z] for y, z in oval(.985, .985, .100, .055, 18)]); V = np.concatenate([[V.mean(0)], V]); i = np.arange(1, 19); F = np.stack([0*i, i, i % 18+1], 1); n = np.array([-1, .15, 0])/1.011; b.add(V, orient(V, F, n), np.tile(n, (19, 1)), 'mirror')
        b.add(*tube([(.415, 1.045, .985), (.395, 1.088, .985)], .004, 5), 'amber', 'ind')
        h = [b.at(x, z, 'side')+[0, .004, 0] for x, z in zip(np.linspace(-.40, -.60, 6), np.linspace(.742, .752, 6))]; b.add(*blade(h, .012, .010, up=(0, 0, 1)), 'paint')
        for y0, y1 in ((-.02, .56), (-.60, -.06)): b.add(*blade([wipe(b, .60-.31*y*y, y) for y in np.linspace(y0, y1, 9)], .006, .009, up=(0, 0, 1)), 'plastic', both=False)
    interior(b, seat_x=-.46, floor=.19, belt=.90, dash_x=.36, back=-1.0, width=.75); liner(b, names=('skin', 'frit'))
    under = k.on('sill') & (k.fnormal()[:, 2] < -.75); k.L[under] = k.lab('under')
    b.finish(dict(sglass='glass', wglass='glass', rglass='glass', frit='gloss', gap='gap', lampf='white', lampf_edge='gloss', band='red', band_edge='gloss', gedge='gloss', sill='carbon', under='under', grille='gloss', duct='gloss', plate='gloss', diff='plastic', slit='gap', vent='gap'))
WHEEL = dict(style='split5', Rw=WR, Rr=.262, Tw=TW, disc=.192)
PAINT = (.36, .006, .012)
SOCKETS = dict(Spoiler=(-2.30, 0, .955), FrontBumper=(2.15, 0, .40), RearBumper=(-2.35, 0, .45), Splitter=(2.15, 0, .113), SkirtL=(0, .93, .118), SkirtR=(0, -.93, .118), Diffuser=(-2.15, 0, .20), Bonnet=(1.3, 0, .84), Roof=(-.45, 0, 1.25), MirrorL=(.335, .985, .985), MirrorR=(.335, -.985, .985), ExhaustL=(-2.318, .51, .262), ExhaustR=(-2.318, -.51, .262), PlateRear=(-2.39, 0, .505), PlateFront=(2.22, 0, .30), HeadlampL=(2.0, .64, .61), HeadlampR=(2.0, -.64, .61))
