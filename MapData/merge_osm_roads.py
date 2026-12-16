import json
import math
import os
import sys
from collections import defaultdict

IN_DIR = sys.argv[1] if len(sys.argv) > 1 else "Northland"
with open(os.path.join(IN_DIR, "osm_roads.json"), "r", encoding="utf-8") as f:
    ways = json.load(f)


def dist_km(a, b):
    dlat = (b[1] - a[1]) * 111.2
    dlon = (b[0] - a[0]) * 89.0
    return math.hypot(dlat, dlon)


def poly_km(pts):
    return sum(dist_km(pts[i], pts[i + 1]) for i in range(len(pts) - 1))


def key_pt(p):
    return (round(p[0], 4), round(p[1], 4))


def tier_of(w):
    if w["dirt"]:
        return ("gravel", True)
    hw = w["hw"]
    if hw in ("motorway", "trunk"):
        return ("highway", False)
    if hw == "primary":
        return ("primary", False)
    if hw == "secondary":
        return ("secondary", False)
    return ("tertiary", False)


# Drop tertiary urban clutter completely; keep highway, primary, secondary, and gravel
groups = defaultdict(list)
for w in ways:
    t = tier_of(w)
    if t[0] == "tertiary":
        continue
    groups[t].append(w)

merged = []
for (tier, is_dirt), items in groups.items():
    adj = defaultdict(list)
    used = [False] * len(items)
    for idx, w in enumerate(items):
        pts = w["pts"]
        adj[key_pt(pts[0])].append((idx, False))
        adj[key_pt(pts[-1])].append((idx, True))

    for idx, w in enumerate(items):
        if used[idx]:
            continue
        used[idx] = True
        chain = list(w["pts"])
        name = w["name"]

        while True:
            k = key_pt(chain[-1])
            nxt = None
            for cand, rev in adj[k]:
                if not used[cand]:
                    nxt = (cand, rev)
                    break
            if not nxt:
                break
            cand, rev = nxt
            used[cand] = True
            cpts = items[cand]["pts"]
            if rev:
                cpts = list(reversed(cpts))
            chain.extend(cpts[1:])

        while True:
            k = key_pt(chain[0])
            prv = None
            for cand, rev in adj[k]:
                if not used[cand]:
                    prv = (cand, rev)
                    break
            if not prv:
                break
            cand, rev = prv
            used[cand] = True
            cpts = items[cand]["pts"]
            if not rev:
                cpts = list(reversed(cpts))
            chain = cpts[:-1] + chain

        km = poly_km(chain)
        min_km = 2.0 if tier == "highway" else 4.0 if tier == "primary" else 6.0
        if km < min_km:
            continue
        merged.append({
            "name": name,
            "tier": tier,
            "dirt": is_dirt,
            "km": round(km, 2),
            "pts": chain,
        })

# Spatial deduplication: prevent parallel dual carriageways and nearby overlapping roads.
# 0.014 deg ~ 1.4 km real (~70 game m at 1:20 scale, well above 18m road width).
CELL = 0.014
occupied = set()


def cell_of(lon, lat):
    return (int(math.floor(lon / CELL)), int(math.floor(lat / CELL)))


def is_near_occupied(lon, lat):
    cx, cy = cell_of(lon, lat)
    for dx in (-1, 0, 1):
        for dy in (-1, 0, 1):
            if (cx + dx, cy + dy) in occupied:
                return True
    return False


def sample_points(pts, step_km=0.5):
    out = [pts[0]]
    for i in range(len(pts) - 1):
        d = dist_km(pts[i], pts[i + 1])
        n = max(1, int(d / step_km))
        for s in range(1, n + 1):
            t = s / n
            out.append([pts[i][0] + (pts[i + 1][0] - pts[i][0]) * t, pts[i][1] + (pts[i + 1][1] - pts[i][1]) * t])
    return out


order = {"highway": 0, "primary": 1, "secondary": 2, "gravel": 3}
merged.sort(key=lambda r: (order[r["tier"]], -r["km"]))

clean = []
for r in merged:
    samples = sample_points(r["pts"], 0.4)
    # Trim/split segments that run right on top of an already-accepted road (e.g. dual carriageway)
    chunks = []
    cur = []
    for p in samples:
        if not is_near_occupied(p[0], p[1]):
            cur.append(p)
        else:
            if len(cur) >= 2:
                chunks.append(cur)
            cur = []
    if len(cur) >= 2:
        chunks.append(cur)

    for ch in chunks:
        km = poly_km(ch)
        if km < (3.0 if r["tier"] != "highway" else 2.0):
            continue
        # Mark cells occupied
        for p in ch:
            occupied.add(cell_of(p[0], p[1]))
        clean.append({
            "name": r["name"],
            "tier": r["tier"],
            "dirt": r["dirt"],
            "km": round(km, 2),
            "pts": [[round(p[0], 5), round(p[1], 5)] for p in ch],
        })
        if len(clean) >= 120:
            break
    if len(clean) >= 120:
        break

total_km = sum(r["km"] for r in clean)
print(f"Clean non-overlapping roads: {len(clean)}, total {total_km:.1f} real km")
for t in ("highway", "primary", "secondary", "gravel"):
    sub = [r for r in clean if r["tier"] == t]
    print(f"  {t}: {len(sub)} roads, {sum(r['km'] for r in sub):.1f} km")

with open(os.path.join(IN_DIR, "merged_roads.json"), "w", encoding="utf-8") as f:
    json.dump(clean, f)

with open(os.path.join(IN_DIR, "merged_roads.txt"), "w", encoding="utf-8") as f:
    for r in clean:
        pts = ";".join(f"{p[0]},{p[1]}" for p in r["pts"])
        name = r["name"].replace("|", " ")
        f.write(f"{name}|{r['tier']}|{1 if r['dirt'] else 0}|{pts}\n")
