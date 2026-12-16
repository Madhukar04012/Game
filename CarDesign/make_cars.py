"""Builds blueprints (SVG) and low-poly LOD meshes (OBJ) for every car in cars.json.

Usage: python make_cars.py            (writes blueprints/ and ../ApexCoast/Assets/Cars/Models/)
Model space: metres, y up, z forward, origin on the ground at the middle of the wheelbase.
"""
import json, math, os, sys
from expand import expand

HERE = os.path.dirname(os.path.abspath(__file__))
BP_DIR = os.path.join(HERE, "blueprints")
MODEL_DIR = os.path.join(HERE, "..", "ApexCoast", "Assets", "Cars", "Models")

# stations per metre and wheel segments for each LOD
LODS = [(10, 16), (4, 10), (1.6, 6)]


def interp(pts, x):
    for (x0, y0), (x1, y1) in zip(pts, pts[1:]):
        if x0 <= x <= x1:
            t = 0 if x1 == x0 else (x - x0) / (x1 - x0)
            return y0 + t * (y1 - y0)
    return pts[-1][1] if x > pts[-1][0] else pts[0][1]


def half_width(c, x):
    """Plan-view half width: full width with rounded nose and tail corners."""
    W, L, rf, rr = c["width"] / 2, c["length"], c["noseRadius"], c["tailRadius"]
    if x < rf:
        return W - rf + math.sqrt(max(rf * rf - (rf - x) ** 2, 0)) * 0.9 + rf * 0.1
    if x > L - rr:
        d = x - (L - rr)
        return W - rr + math.sqrt(max(rr * rr - d * d, 0)) * 0.9 + rr * 0.1
    return W


def arch_bottom(c, x):
    """Underside height: ground clearance, raised into a round arch over each wheel."""
    ra = c["wheelRadius"] + 0.04
    y = c["clearance"]
    for wx in (c["frontWheelX"], c["frontWheelX"] + c["wheelbase"]):
        dx = abs(x - wx)
        if dx < ra:
            y = max(y, c["wheelRadius"] + math.sqrt(ra * ra - dx * dx))
    return y


def section(c, x):
    """12-point cross-section (x across, y up): left half P0..P5 then the mirror, going around.
    P0-P1 inner wheel-well wall, P1-P2 fender underside, P2-P3 side, P3-P4-P5 shoulder or glass, P5-P6 roof.
    Over a wheel that stands taller than the hood, P4 becomes a raised fender lip and the hood sits inboard of it."""
    w, top, ay = half_width(c, x), interp(c["profile"], x), arch_bottom(c, x)
    clr = c["clearance"]
    x_in = c["track"] / 2 - c["tyreWidth"] / 2 - 0.03
    d = min(0.12, (top - clr) * 0.3)
    side_bot = max(ay, clr + d)
    b = max(min(c["beltline"], top - 0.04), side_bot + 0.02)
    t = max(0.0, min(1.0, (top - c["beltline"]) / 0.25))
    t = t * t * (3 - 2 * t)
    wt = (w - 0.06) + t * (c["roofWidth"] / 2 - (w - 0.06))
    fy = ay + 0.06
    fender = ay > clr + 1e-6 and fy > top - 0.02
    if fender:
        b = max(b, fy)
        wt = min(wt, x_in - 0.05)
        p4 = (x_in, fy)
    else:
        p4 = ((w + wt) / 2, (b + top) / 2)
    left = [(x_in, clr), (x_in, min(ay, top - 0.05)), (w, side_bot), (w, b), p4, (wt, top)]
    glass = (not fender) and top - c["beltline"] > 0.12 and x <= c.get("glassEnd", c["length"])
    return [(-px, py) for px, py in left] + [(px, py) for px, py in reversed(left)], glass


def stations(c, per_m):
    L = c["length"]
    xs = {round(L * i / max(2, int(L * per_m)), 4) for i in range(max(2, int(L * per_m)) + 1)}
    xs |= {p[0] for p in c["profile"]}          # keep profile corners sharp
    ra = c["wheelRadius"] + 0.04                 # arch edges and a few arch steps
    for wx in (c["frontWheelX"], c["frontWheelX"] + c["wheelbase"]):
        n = max(2, int(per_m * 0.8))
        xs |= {round(wx + ra * math.cos(math.pi * k / n), 4) for k in range(n + 1)}
    return sorted(xs)


# face material per section edge (edge i joins point i and i+1)
EDGE_MAT = ["Trim", "Trim", "Paint", "Glass", "Glass", "Paint", "Glass", "Glass", "Paint", "Trim", "Trim", "Trim"]


def body_mesh(c, per_m):
    zmid = c["frontWheelX"] + c["wheelbase"] / 2
    verts, faces = [], []  # faces: (material, (a, b, c))
    rings = []
    for x in stations(c, per_m):
        pts, glass = section(c, x)
        base = len(verts)
        verts += [(px, py, zmid - x) for px, py in pts]  # z forward
        rings.append((base, glass))
    n = 12
    for (a, ga), (b, gb) in zip(rings, rings[1:]):
        for i in range(n):
            j = (i + 1) % n
            mat = EDGE_MAT[i]
            if mat == "Glass" and not (ga and gb):
                mat = "Paint"
            p, q, r, s = a + i, a + j, b + j, b + i
            faces += [(mat, (p, q, r)), (mat, (p, r, s))]
    for (ring, _), flip, mat in ((rings[0], False, "Paint"), (rings[-1], True, "Paint")):
        for i in range(1, n - 1):
            tri = (ring, ring + i, ring + i + 1)
            faces.append((mat, tri[::-1] if flip else tri))
    return verts, faces


def surface_x(c, y, rear):
    """Where the nose (or tail) surface is at height y, scanning in from the end."""
    L = c["length"]
    steps = [i * 0.01 for i in range(int(L * 100) + 1)]
    for x in (reversed(steps) if rear else steps):
        if interp(c["profile"], x) >= y:
            return x
    return L / 2


def lamp_parts(c):
    """Lamp and grille boxes: (material, centre xyz in model space, size xyz). Defines each car's face."""
    zmid = c["frontWheelX"] + c["wheelbase"] / 2
    parts = []
    for end, rear in (("front", False), ("rear", True)):
        spec = c.get(end, {})
        for key, mat in (("grille", "Trim"), ("lamps", "TailLights" if rear else "Lights")):
            if key not in spec:
                continue
            y, h, w, inset = (spec[key] + [0])[:4]
            x = surface_x(c, y + h / 2, rear)
            hw = half_width(c, x)
            z = zmid - x + (-0.02 if rear else 0.02)
            if key == "grille" or w >= 2 * hw - 0.1:        # one centred piece
                parts.append((mat, (0, y, z), (min(w, 2 * hw - 0.1), h, 0.10)))
            else:
                for sgn in (-1, 1):
                    parts.append((mat, (sgn * (hw - inset - w / 2), y, z), (w, h, 0.10)))
    return parts


def extra_parts(c):
    """Mirrors on every car, plus an optional rear wing ("wing": small|big) and roof rack ("rack": true)."""
    zmid = c["frontWheelX"] + c["wheelbase"] / 2
    L, parts = c["length"], []
    pr = c["profile"]
    base = [pr[i][0] for i in range(len(pr) - 1) if pr[i + 1][1] - pr[i][1] > 0.2 * c["height"] and pr[i][0] < c["length"] / 2]
    if base:  # mirrors just behind the windscreen base, on the door top
        x = base[0] + 0.12
        hw = half_width(c, x)
        for sgn in (-1, 1):
            parts.append(("Paint", (sgn * (hw + 0.06), c["beltline"] + 0.07, zmid - x), (0.12, 0.08, 0.14)))
    wing = c.get("wing")
    if wing:
        big = wing == "big"
        x = L - (0.32 if big else 0.18)
        deck = interp(c["profile"], x)
        h = 0.26 if big else 0.07
        span = c["width"] * (0.92 if big else 0.8)
        parts.append(("Trim", (0, deck + h, zmid - x), (span, 0.035, 0.34 if big else 0.2)))
        for sgn in (-1, 1):
            parts.append(("Trim", (sgn * span * 0.32, deck + h / 2, zmid - x), (0.04, h, 0.12)))
            if big:  # end plates
                parts.append(("Trim", (sgn * span / 2, deck + h + 0.02, zmid - x), (0.02, 0.16, 0.38)))
    if c.get("rack"):
        roof = [x for x, y in c["profile"] if y >= c["height"] - 0.02]
        x0, x1 = roof[0] + 0.15, roof[-1] - 0.1
        rw = c["roofWidth"] / 2 - 0.08
        for sgn in (-1, 1):
            parts.append(("Trim", (sgn * rw, c["height"] + 0.05, zmid - (x0 + x1) / 2), (0.05, 0.05, x1 - x0)))
        for k in range(4):
            xx = x0 + (x1 - x0) * (k + 0.5) / 4
            parts.append(("Trim", (0, c["height"] + 0.07, zmid - xx), (2 * rw, 0.03, 0.05)))
    return parts


def box(verts, faces, mat, centre, size):
    base = len(verts)
    cx, cy, cz = centre
    hx, hy, hz = (v / 2 for v in size)
    verts += [(cx + sx * hx, cy + sy * hy, cz + sz * hz) for sx in (-1, 1) for sy in (-1, 1) for sz in (-1, 1)]
    quads = [(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)]
    tris = [(mat, (base + a, base + b, base + c)) for q in quads for a, b, c in ((q[0], q[1], q[2]), (q[0], q[2], q[3]))]
    faces += orient(verts, tris, centre)


def wheel_mesh(c, seg):
    """One wheel centred on the origin, axle along x: tread, black sidewall ring, inset silver rim."""
    r, hw = c["wheelRadius"], c["tyreWidth"] / 2
    ri = r * 0.64
    verts, faces = [], []
    rings = {}
    for name, side, rad in (("oL", -hw, r), ("oR", hw, r), ("iL", -hw + 0.02, ri), ("iR", hw - 0.02, ri)):
        rings[name] = len(verts)
        verts += [(side, rad * math.cos(2 * math.pi * k / seg), rad * math.sin(2 * math.pi * k / seg)) for k in range(seg)]
    ci = len(verts)
    verts += [(-hw + 0.04, 0, 0), (hw - 0.04, 0, 0)]
    for k in range(seg):
        j = (k + 1) % seg
        for a, b, mat in (("oL", "oR", "Tyre"), ("oL", "iL", "Tyre"), ("oR", "iR", "Tyre")):
            A, B = rings[a], rings[b]
            faces += [(mat, (A + k, B + k, B + j)), (mat, (A + k, B + j, A + j))]
        faces += [("Rim", (ci, rings["iL"] + j, rings["iL"] + k)), ("Rim", (ci + 1, rings["iR"] + k, rings["iR"] + j))]
    return verts, faces


def signed_volume(verts, faces):
    v = 0.0
    for _, (a, b, cc) in faces:
        (x1, y1, z1), (x2, y2, z2), (x3, y3, z3) = verts[a], verts[b], verts[cc]
        v += (x1 * (y2 * z3 - y3 * z2) - x2 * (y1 * z3 - y3 * z1) + x3 * (y1 * z2 - y2 * z1)) / 6
    return v


def orient(verts, faces, centre):
    """Flip each face whose normal points back toward the centre (shapes here are near-convex)."""
    out = []
    for m, (a, b, cc) in faces:
        p, q, r = verts[a], verts[b], verts[cc]
        u = [q[i] - p[i] for i in range(3)]
        v = [r[i] - p[i] for i in range(3)]
        n = (u[1] * v[2] - u[2] * v[1], u[2] * v[0] - u[0] * v[2], u[0] * v[1] - u[1] * v[0])
        d = [(p[i] + q[i] + r[i]) / 3 - centre[i] for i in range(3)]
        out.append((m, (a, b, cc) if sum(n[i] * d[i] for i in range(3)) >= 0 else (a, cc, b)))
    assert signed_volume(verts, out) > 0
    return out


def write_obj(path, name, verts, faces, mtl):
    with open(path, "w") as f:
        f.write(f"# Apex Coast {name}\nmtllib {mtl}\no {name}\n")
        for x, y, z in verts:
            f.write(f"v {x:.4f} {y:.4f} {z:.4f}\n")
        for mat in sorted({m for m, _ in faces}):
            f.write(f"usemtl {mat}\n")
            for m, (a, b, cc) in faces:
                if m == mat:
                    f.write(f"f {a + 1} {b + 1} {cc + 1}\n")


def hex_rgb(h):
    return tuple(int(h[i:i + 2], 16) / 255 for i in (1, 3, 5))


def write_mtl(path, c):
    cols = {"Paint": hex_rgb(c["paint"]), "Glass": (0.10, 0.14, 0.18), "Trim": (0.12, 0.12, 0.13),
            "Lights": (0.95, 0.93, 0.82), "TailLights": (0.80, 0.06, 0.08), "Tyre": (0.06, 0.06, 0.06), "Rim": (0.70, 0.72, 0.75)}
    with open(path, "w") as f:
        for n, (r, g, b) in cols.items():
            f.write(f"newmtl {n}\nKd {r:.3f} {g:.3f} {b:.3f}\n\n")


# ---------------- blueprints ----------------

def svg_poly(pts, cls):
    return f'<polygon class="{cls}" points="' + " ".join(f"{x:.1f},{y:.1f}" for x, y in pts) + '"/>'


def dim(x1, y1, x2, y2, label, vertical=False):
    mx, my = (x1 + x2) / 2, (y1 + y2) / 2
    t = (f'<text x="{mx - 6:.1f}" y="{my:.1f}" class="dt" transform="rotate(-90 {mx - 6:.1f} {my:.1f})">{label}</text>'
         if vertical else f'<text x="{mx:.1f}" y="{my - 5:.1f}" class="dt">{label}</text>')
    return f'<line class="dim" x1="{x1:.1f}" y1="{y1:.1f}" x2="{x2:.1f}" y2="{y2:.1f}" marker-start="url(#a)" marker-end="url(#a)"/>' + t


def blueprint(c):
    S = 100  # px per metre
    L, W, H = c["length"], c["width"], c["height"]
    fx, wb, r, clr = c["frontWheelX"], c["wheelbase"], c["wheelRadius"], c["clearance"]
    out = []
    # SIDE view (front to the left) at origin (60, 80)
    ox, gy = 60, 80 + H * S
    top = [(ox + x * S, gy - interp(c["profile"], x) * S) for x in stations(c, 20)]
    side = top + [(ox + x * S, gy - arch_bottom(c, x) * S) for x in reversed(stations(c, 20))]  # underside with wheel arches
    out.append(svg_poly(side, "body"))
    gl = [(ox + x * S, gy - y * S) for x, y in c["profile"] if y > c["beltline"] + 0.05 and x <= c.get("glassEnd", L)]
    if len(gl) >= 2:  # greenhouse
        out.append(svg_poly([(gl[0][0], gy - c["beltline"] * S)] + gl + [(gl[-1][0], gy - c["beltline"] * S)], "glass"))
    out.append(f'<line class="thin" x1="{ox}" y1="{gy - c["beltline"] * S:.1f}" x2="{ox + L * S:.1f}" y2="{gy - c["beltline"] * S:.1f}"/>')
    for wx in (fx, fx + wb):
        out.append(f'<circle class="tyre" cx="{ox + wx * S:.1f}" cy="{gy - r * S:.1f}" r="{r * S:.1f}"/>')
        out.append(f'<circle class="rim" cx="{ox + wx * S:.1f}" cy="{gy - r * S:.1f}" r="{r * S * 0.62:.1f}"/>')
    zmid = fx + wb / 2
    for mat, (px, py, pz), (sx, sy, sz) in extra_parts(c) + lamp_parts(c):
        if px <= 0:  # draw each part once (near side)
            cls = {"Lights": "lamp", "TailLights": "lamp"}.get(mat, "trim")
            out.append(f'<rect class="{cls}" x="{ox + (zmid - pz - sz / 2) * S:.1f}" y="{gy - (py + sy / 2) * S:.1f}" width="{sz * S:.1f}" height="{sy * S:.1f}"/>')
    out.append(f'<line class="ground" x1="{ox - 30}" y1="{gy}" x2="{ox + L * S + 30:.1f}" y2="{gy}"/>')
    out.append(dim(ox, gy + 28, ox + L * S, gy + 28, f"length {L:.2f} m"))
    out.append(dim(ox + fx * S, gy + 55, ox + (fx + wb) * S, gy + 55, f"wheelbase {wb:.2f} m"))
    out.append(dim(ox + L * S + 25, gy, ox + L * S + 25, gy - H * S, f"{H:.2f} m", True))
    out.append(f'<text class="vt" x="{ox}" y="60">SIDE</text>')

    # TOP view under side view
    ty = gy + 110 + W / 2 * S
    xs = stations(c, 20)
    plan = [(ox + x * S, ty - half_width(c, x) * S) for x in xs] + [(ox + x * S, ty + half_width(c, x) * S) for x in reversed(xs)]
    out.append(svg_poly(plan, "body"))
    cab = [p for p in c["profile"] if p[1] > c["beltline"] + 0.05 and p[0] <= c.get("glassEnd", L)]
    if cab:
        x0, x1, rw = cab[0][0], cab[-1][0], c["roofWidth"] / 2
        out.append(svg_poly([(ox + x0 * S, ty - rw * S), (ox + x1 * S, ty - rw * S * 0.92),
                             (ox + x1 * S, ty + rw * S * 0.92), (ox + x0 * S, ty + rw * S)], "glass"))
        roof = [p for p in c["profile"] if p[1] > c["height"] - 0.06]
        out.append(f'<rect class="roof" x="{ox + roof[0][0] * S:.1f}" y="{ty - rw * S * 0.85:.1f}" width="{(roof[-1][0] - roof[0][0]) * S:.1f}" height="{rw * S * 1.7:.1f}"/>')
    tw = c["track"] / 2
    for wx in (fx, fx + wb):
        for sgn in (-1, 1):
            out.append(f'<rect class="tyre" x="{ox + (wx - r) * S:.1f}" y="{ty + sgn * tw * S - c["tyreWidth"] / 2 * S:.1f}" width="{2 * r * S:.1f}" height="{c["tyreWidth"] * S:.1f}"/>')
    out.append(f'<line class="thin" stroke-dasharray="6 4" x1="{ox - 20}" y1="{ty}" x2="{ox + L * S + 20:.1f}" y2="{ty}"/>')
    out.append(dim(ox + L * S + 25, ty + W / 2 * S, ox + L * S + 25, ty - W / 2 * S, f"{W:.2f} m", True))
    out.append(f'<text class="vt" x="{ox}" y="{ty - W / 2 * S - 12:.1f}">TOP</text>')

    # FRONT and REAR views to the right
    def end_view(cx, label, x_at, lights_y):
        xs = stations(c, 20)
        best = section(c, max(xs, key=lambda x: interp(c["profile"], x)))[0]  # section through the roof
        pts = [(cx + px * S, gy - py * S) for px, py in best]
        s = [svg_poly(pts, "body")]
        g = [(cx + px * S, gy - py * S) for px, py in best[3:9]]
        s.append(svg_poly(g, "glass"))
        for sgn in (-1, 1):
            s.append(f'<rect class="tyre" x="{cx + (sgn * tw - c["tyreWidth"] / 2) * S:.1f}" y="{gy - 2 * r * S:.1f}" width="{c["tyreWidth"] * S:.1f}" height="{2 * r * S:.1f}"/>')
        zsign = -1 if label == "REAR" else 1
        for mat, (px, py, pz), (sx, sy, sz) in lamp_parts(c):
            if (pz > 0) == (zsign > 0):
                cls = "trim" if mat == "Trim" else "lamp"
                s.append(f'<rect class="{cls}" x="{cx + (px - sx / 2) * S:.1f}" y="{gy - (py + sy / 2) * S:.1f}" width="{sx * S:.1f}" height="{sy * S:.1f}" rx="3"/>')
        s.append(f'<line class="ground" x1="{cx - W / 2 * S - 25:.1f}" y1="{gy}" x2="{cx + W / 2 * S + 25:.1f}" y2="{gy}"/>')
        s.append(dim(cx - W / 2 * S, gy + 28, cx + W / 2 * S, gy + 28, f"width {W:.2f} m"))
        s.append(dim(cx - tw * S, gy + 55, cx + tw * S, gy + 55, f"track {c['track']:.2f} m"))
        s.append(f'<text class="vt" x="{cx - W / 2 * S:.1f}" y="60">{label}</text>')
        return s

    fx_c = ox + L * S + 100 + W / 2 * S
    out += end_view(fx_c, "FRONT", 0.3, interp(c["profile"], 0.25) - 0.12)
    out += end_view(fx_c + W * S + 90, "REAR", L - 0.3, interp(c["profile"], L - 0.15) - 0.14)

    width = fx_c + W * S * 1.5 + 150
    height = ty + W / 2 * S + 150
    # title block
    tb = (f'<rect class="tb" x="{width - 430:.1f}" y="{height - 125:.1f}" width="400" height="100"/>'
          f'<text class="title" x="{width - 415:.1f}" y="{height - 88:.1f}">{c["name"].upper()}</text>'
          f'<text class="sub" x="{width - 415:.1f}" y="{height - 62:.1f}">Class {c["class"]} · {c["drivetrain"]} · {c["massKg"]} kg · {c["powerKw"]} kW</text>'
          f'<text class="sub" x="{width - 415:.1f}" y="{height - 40:.1f}">Apex Coast original design · scale 1 m = 100 units</text>')
    css = ("svg{background:#0f3a63}.body{fill:#14497a;stroke:#e8f1ff;stroke-width:2}.glass{fill:#0b2c4d;stroke:#9cc3ec;stroke-width:1.2}"
           ".roof{fill:none;stroke:#9cc3ec;stroke-width:1}.tyre{fill:#0a2440;stroke:#e8f1ff;stroke-width:1.5}.rim{fill:none;stroke:#9cc3ec;stroke-width:1.2}"
           ".lamp{fill:none;stroke:#ffd27a;stroke-width:1.5}.trim{fill:none;stroke:#9cc3ec;stroke-width:1}.thin{stroke:#9cc3ec;stroke-width:0.8}"
           ".ground{stroke:#6f9cc9;stroke-width:1}.dim{stroke:#ffd27a;stroke-width:1}.dt{fill:#ffd27a;font:13px monospace;text-anchor:middle}"
           ".vt{fill:#e8f1ff;font:bold 15px monospace;letter-spacing:3px}.tb{fill:none;stroke:#e8f1ff;stroke-width:1.5}"
           ".title{fill:#fff;font:bold 24px monospace}.sub{fill:#cfe0f5;font:13px monospace}")
    grid = '<pattern id="g" width="20" height="20" patternUnits="userSpaceOnUse"><path d="M20 0H0V20" fill="none" stroke="#1b4f80" stroke-width="0.6"/></pattern>'
    marker = '<marker id="a" viewBox="0 0 10 10" refX="5" refY="5" markerWidth="7" markerHeight="7" orient="auto-start-reverse"><path d="M0 0L10 5L0 10z" fill="#ffd27a"/></marker>'
    return (f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {width:.0f} {height:.0f}" width="{width:.0f}" height="{height:.0f}">'
            f'<style>{css}</style><defs>{grid}{marker}</defs><rect width="100%" height="100%" fill="url(#g)"/>'
            + "".join(out) + tb + "</svg>")


def main():
    data = json.load(open(os.path.join(HERE, "cars.json")))
    data["cars"] = [expand(c) for c in data["cars"] + json.load(open(os.path.join(HERE, "cars_more.json")))]
    json.dump(data, open(os.path.join(HERE, "cars_full.json"), "w"), indent=1)
    os.makedirs(BP_DIR, exist_ok=True)
    for c in data["cars"]:
        # sanity checks on the design data
        assert c["length"] - c["frontWheelX"] - c["wheelbase"] > c["wheelRadius"], c["id"] + ": rear overhang shorter than a wheel"
        assert c["frontWheelX"] > c["wheelRadius"], c["id"] + ": front overhang shorter than a wheel"
        assert c["track"] + c["tyreWidth"] <= c["width"] + 0.01, c["id"] + ": wheels stick out of the body"
        assert abs(max(p[1] for p in c["profile"]) - c["height"]) < 0.02, c["id"] + ": profile height != height"
        with open(os.path.join(BP_DIR, c["id"] + ".svg"), "w", encoding="utf-8") as f:
            f.write(blueprint(c))
        d = os.path.join(MODEL_DIR, c["id"])
        os.makedirs(d, exist_ok=True)
        write_mtl(os.path.join(d, c["id"] + ".mtl"), c)
        for i, (per_m, seg) in enumerate(LODS):
            v, fc = body_mesh(c, per_m)
            fc = orient(v, fc, (0, c["height"] * 0.45, 0))
            for part in lamp_parts(c) + extra_parts(c):
                box(v, fc, *part)
            # CarPrefabBuilder assigns materials by this sorted order, so every body needs all five
            assert sorted({m for m, _ in fc}) == ["Glass", "Lights", "Paint", "TailLights", "Trim"], c["id"]
            write_obj(os.path.join(d, f"{c['id']}_Body_LOD{i}.obj"), f"{c['id']}_Body_LOD{i}", v, fc, c["id"] + ".mtl")
            wv, wf = wheel_mesh(c, seg)
            wf = orient(wv, wf, (0, 0, 0))
            write_obj(os.path.join(d, f"{c['id']}_Wheel_LOD{i}.obj"), f"{c['id']}_Wheel_LOD{i}", wv, wf, c["id"] + ".mtl")
            if i == 0: print(f"{c['id']} LOD{i}: body {len(fc)} tris, wheel {len(wf)} tris, total {len(fc) + 4 * len(wf)}")
    json.dump(data, open(os.path.join(MODEL_DIR, "cars.json"), "w"), indent=2)


if __name__ == "__main__":
    sys.exit(main())
