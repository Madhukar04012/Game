"""Fills in a compact car record (body type + key sizes) into the full record make_cars.py draws.

Compact keys: id, name, class, arch, L, W, H, WB, kg, kW, drive, paint, engine, note, front, rear (lamp styles).
Any full key already present (profile, track, wheelRadius, ...) wins over the worked-out value.
"""
import hashlib, math

# side profile as (x / length, y / height), belt / height, roof width / width, share of overhang at the front, aero factor
ARCH = {
    "hatch":     ([(0, .31), (.01, .43), (.06, .5), (.22, .59), (.33, .65), (.52, 1), (.83, .98), (.96, .9), (.99, .68), (1, .35)], .66, .72, .55, .85),
    "notch":     ([(0, .33), (.01, .5), (.08, .58), (.28, .66), (.38, .7), (.52, 1), (.71, 1), (.81, .73), (.97, .71), (1, .36)], .63, .74, .48, .9),
    "wagon":     ([(0, .32), (.01, .46), (.07, .53), (.24, .6), (.33, .66), (.47, .99), (.6, 1), (.93, .97), (.99, .86), (1, .38)], .64, .74, .5, .85),
    "coupe":     ([(0, .29), (.02, .44), (.09, .51), (.28, .6), (.38, .63), (.52, .98), (.66, 1), (.85, .77), (.96, .74), (.99, .71), (1, .35)], .63, .68, .5, 1.0),
    "fastback":  ([(0, .38), (.01, .6), (.06, .64), (.35, .68), (.45, .98), (.58, 1), (.86, .74), (.98, .73), (.99, .7), (1, .41)], .68, .72, .45, .95),
    "roadster":  ([(0, .34), (.02, .52), (.1, .6), (.38, .7), (.46, .73), (.55, 1), (.58, .8), (.94, .78), (.99, .72), (1, .38)], .7, .62, .5, .9),
    "kei":       ([(0, .34), (.01, .48), (.07, .54), (.2, .6), (.3, .64), (.42, .98), (.62, 1), (.75, .7), (.98, .68), (1, .38)], .64, .74, .5, .85),
    "mid":       ([(0, .24), (.03, .42), (.22, .56), (.33, .66), (.45, 1), (.58, 1), (.8, .8), (.97, .78), (.99, .74), (1, .38)], .62, .58, .42, 1.05),
    "hyper":     ([(0, .2), (.03, .38), (.24, .54), (.37, .64), (.47, 1), (.6, 1), (.83, .82), (.97, .8), (.99, .76), (1, .36)], .6, .55, .42, 1.1),
    "proto":     ([(0, .16), (.03, .3), (.24, .5), (.36, .6), (.46, 1), (.6, .98), (.74, .8), (.9, .86), (.98, .86), (1, .5)], .58, .5, .4, 1.05),
    "suv":       ([(0, .38), (.01, .52), (.06, .6), (.24, .65), (.32, .68), (.42, .99), (.5, 1), (.96, .99), (.99, .9), (1, .42)], .62, .8, .48, .78),
    "pickup":    ([(0, .4), (.01, .54), (.06, .62), (.26, .67), (.34, .7), (.43, .99), (.6, 1), (.62, .66), (.98, .66), (1, .44)], .64, .8, .45, .78),
    "van":       ([(0, .38), (.01, .5), (.07, .56), (.13, .66), (.24, 1), (.97, .99), (.99, .94), (1, .45)], .58, .9, .32, .72),
    "buggy":     ([(0, .45), (.02, .58), (.18, .62), (.36, .66), (.44, 1), (.66, 1), (.72, .72), (.96, .7), (1, .5)], .66, .72, .5, .7),
}

CLASS = {  # wheel radius, clearance, front grip, rear grip
    "D Street": (.30, .14, 1.15, 1.08), "C Sport": (.32, .12, 1.15, 1.0), "B Muscle": (.34, .13, 1.05, .9),
    "B Off-road": (.38, .26, 1.05, 1.0), "A Super": (.34, .10, 1.25, 1.15), "S Hyper": (.35, .10, 1.35, 1.25),
    "X Extreme": (.34, .06, 1.5, 1.4), "Fun": (.30, .16, 1.0, .95),
}

DRIVE = {"FWD": 0.0, "RWD": 1.0, "AWD": 0.6, "4WD": 0.5}

# lamp styles: (y / height, h / height, w / width, inset / width) ; grille as (y / height, h / height, w / width)
FRONT = {
    "slim":  {"lamps": (.47, .05, .21, .05), "grille": (.24, .11, .5)},
    "round": {"lamps": (.48, .1, .09, .07), "grille": (.42, .12, .42)},
    "tall":  {"lamps": (.5, .12, .13, .04), "grille": (.3, .14, .45)},
    "bar":   {"lamps": (.5, .045, 1.2, 0), "grille": (.26, .12, .62)},
    "quad":  {"lamps": (.48, .07, .2, .06), "grille": (.46, .12, .8)},
    "wide":  {"lamps": (.5, .07, .26, .03), "grille": (.33, .16, .7)},
}
REAR = {
    "bar":   {"lamps": (.66, .05, 1.2, 0), "grille": (.24, .08, .5)},
    "pair":  {"lamps": (.6, .08, .27, .05), "grille": (.25, .07, .55)},
    "tall":  {"lamps": (.66, .16, .07, .02), "grille": (.22, .06, .6)},
    "round": {"lamps": (.62, .08, .08, .1), "grille": (.24, .08, .8)},
    "slim":  {"lamps": (.7, .035, .3, .04), "grille": (.22, .1, .7)},
}


def vary(pts, key):
    """Small fixed per-car tweaks so cars sharing a body type still look different:
    cabin slides forward or back, hood and tail heights change a little. Same id = same shape."""
    h = int(hashlib.md5(key.encode()).hexdigest(), 16)
    dx = ((h % 81) - 40) / 1000                  # cabin shift, -4%..+4% of length
    hood = 1 + (((h >> 8) % 61) - 30) / 1000     # -3%..+3%
    tail = 1 + (((h >> 16) % 61) - 30) / 1000
    out = []
    for i, (x, y) in enumerate(pts):
        if 0 < i < len(pts) - 1 and y >= .9:
            x += dx                               # windscreen top and roof points
        if y < .9:
            y *= hood if x < .5 else tail
        out.append((x, min(y, 1.0)))
    for i in range(1, len(out)):                  # keep x increasing
        if out[i][0] <= out[i - 1][0]:
            out[i] = (out[i - 1][0] + .005, out[i][1])
    return out


def expand(c):
    if "profile" in c and "arch" not in c:
        return c  # already a full hand-made record
    pts, belt, roof, fo, aero = ARCH[c["arch"]]
    L, W, H, WB = c["L"], c["W"], c["H"], c["WB"]
    wr, clr, fg, rg = CLASS[c["class"]]
    wr = c.get("wheelRadius", wr)
    tyre = round(min(.33, .175 + c["kW"] * .00018), 3)
    track = round(W - tyre - .05, 3)
    kgkw = c["kg"] / c["kW"]
    t100 = max(2.0 if c["drive"] in ("AWD", "4WD") else 2.4, round(1.27 + .727 * kgkw, 1))
    vmax = min(450, round(41 * c["kW"] ** (1 / 3) * aero / 5) * 5)
    out = {
        "id": c["id"], "name": c["name"], "class": c["class"], "body": c["arch"].title(), "paint": c["paint"],
        "tagline": c["note"].split(". ")[0] + ".", "length": L, "width": W, "height": H, "wheelbase": WB,
        "frontWheelX": round((L - WB) * fo, 3), "track": track, "wheelRadius": wr, "tyreWidth": tyre,
        "clearance": c.get("clearance", clr), "beltline": round(H * belt, 3), "roofWidth": round(W * roof, 3),
        "noseRadius": c.get("noseRadius", .3), "tailRadius": c.get("tailRadius", .22),
        "profile": [[round(x * L, 3), round(y * H, 3)] for x, y in vary(pts, c["id"])],
        "massKg": c["kg"], "powerKw": c["kW"], "torqueNm": int(round(c["kW"] * 1.9, -1)), "engine": c["engine"],
        "drivetrain": c["drive"], "frontWeight": c.get("frontWeight", {"mid": .42, "hyper": .42, "proto": .42}.get(c["arch"], .55)),
        "gearbox": c.get("gearbox", "6-speed"), "zeroTo100": t100, "topSpeedKmh": vmax,
        "tyres": f'{int(tyre * 1000 // 5 * 5)} mm wide, {round(wr * 2 * 39.37)} in overall',
        "handling": c["note"],
        "front": {k: [round(v[0] * H, 3), round(v[1] * H, 3), round(v[2] * W, 3)] + ([round(v[3] * W, 3)] if len(v) > 3 else [])
                  for k, v in FRONT[c["front"]].items()},
        "rear": {k: [round(v[0] * H, 3), round(v[1] * H, 3), round(v[2] * W, 3)] + ([round(v[3] * W, 3)] if len(v) > 3 else [])
                 for k, v in REAR[c["rear"]].items()},
        "wing": c.get("wing"), "rack": c.get("rack", False),
        "game": {"mass": c["kg"], "halfTrack": round(track / 2, 3), "frontAxle": round(WB / 2, 3), "rearAxle": round(-WB / 2, 3),
                 "driveForce": int(round(min(40000, 3000 + 26 * c["kW"]), -2)), "topSpeed": round(vmax / 3.6, 1),
                 "rearDriveShare": DRIVE[c["drive"]], "frontGrip": fg, "rearGrip": rg, "wheelRadius": wr,
                 "springK": int(round(c["kg"] * 30, -2)), "damper": int(round(c["kg"] * 3.2, -2))},
    }
    if c["arch"] in ("mid", "hyper", "proto"):  # engine cover behind the cabin is painted, not glass
        roof_end = max(x for x, y in out["profile"] if y >= .98 * H)
        out["glassEnd"] = round(roof_end + .05 * L, 3)
    # lamps must sit below the roof line near each end: pull any that would float above it down
    for end, x in (("front", .08 * L), ("rear", .92 * L)):
        top = max(y for xx, y in out["profile"] if (xx <= x if end == "front" else xx >= x))
        for k, v in out[end].items():
            if v[0] + v[1] / 2 > top - .03:
                v[0] = round(top - .03 - v[1] / 2, 3)
    return out


if __name__ == "__main__":  # self-check on one compact record
    r = expand({"id": "T", "name": "T", "class": "C Sport", "arch": "coupe", "L": 4.3, "W": 1.8, "H": 1.3, "WB": 2.6,
                "kg": 1300, "kW": 240, "drive": "RWD", "paint": "#ff0000", "engine": "x", "note": "A. B", "front": "slim", "rear": "bar"})
    assert abs(max(p[1] for p in r["profile"]) - 1.3) < 1e-6 and r["track"] + r["tyreWidth"] <= 1.8
    assert 4 < r["zeroTo100"] < 7 and 220 < r["topSpeedKmh"] < 300, (r["zeroTo100"], r["topSpeedKmh"])
    print("expand ok", r["zeroTo100"], r["topSpeedKmh"], r["game"]["driveForce"])
