import json
import math
import os
import sys
import urllib.request
import osmium

OUT_DIR = sys.argv[1] if len(sys.argv) > 1 else "Northland"
os.makedirs(OUT_DIR, exist_ok=True)
PBF_PATH = os.path.join(OUT_DIR, "new-zealand-latest.osm.pbf")
URL = "https://download.geofabrik.de/australia-oceania/new-zealand-latest.osm.pbf"

# Bounding box: Hamilton (-38.05) to Northland (-34.85), West Coast (173.30) to East Coast (175.65)
MIN_LAT, MAX_LAT = -38.05, -34.85
MIN_LON, MAX_LON = 173.30, 175.65

if not os.path.exists(PBF_PATH):
    print(f"Downloading {URL} ...")
    req = urllib.request.Request(URL, headers={"User-Agent": "apex-coast-map/1.0"})
    with urllib.request.urlopen(req, timeout=300) as resp, open(PBF_PATH, "wb") as f:
        while True:
            chunk = resp.read(1024 * 1024)
            if not chunk:
                break
            f.write(chunk)
    print(f"Downloaded {os.path.getsize(PBF_PATH)/1e6:.1f} MB")
else:
    print(f"Using cached {PBF_PATH} ({os.path.getsize(PBF_PATH)/1e6:.1f} MB)")


def in_bbox(lat, lon):
    return MIN_LAT <= lat <= MAX_LAT and MIN_LON <= lon <= MAX_LON


def rdp(pts, eps_deg):
    if len(pts) <= 2:
        return pts
    ax, ay = pts[0]
    bx, by = pts[-1]
    dx, dy = bx - ax, by - ay
    denom = math.hypot(dx, dy)
    best_d, idx = -1.0, 0
    for i in range(1, len(pts) - 1):
        px, py = pts[i]
        if denom == 0.0:
            d = math.hypot(px - ax, py - ay)
        else:
            d = abs(dy * px - dx * py + bx * ay - by * ax) / denom
        if d > best_d:
            best_d, idx = d, i
    if best_d > eps_deg:
        left = rdp(pts[: idx + 1], eps_deg)
        right = rdp(pts[idx:], eps_deg)
        return left[:-1] + right
    return [pts[0], pts[-1]]


WANTED_HW = {"motorway", "trunk", "primary", "secondary", "tertiary", "unclassified"}
GRAVEL_SURF = {"gravel", "unpaved", "dirt", "compacted", "fine_gravel", "earth", "sand", "ground"}
WANTED_PLACES = {"city", "town", "suburb", "village"}


class Extractor(osmium.SimpleHandler):
    def __init__(self):
        super().__init__()
        self.roads = []
        self.places = []

    def node(self, n):
        if not n.location.valid():
            return
        lat, lon = n.location.lat, n.location.lon
        if not in_bbox(lat, lon):
            return
        tags = n.tags
        name = tags.get("name")
        if not name:
            return
        pl = tags.get("place")
        nat = tags.get("natural")
        kind = pl if pl in WANTED_PLACES else (nat if nat in ("beach", "bay", "peak") else None)
        if kind:
            self.places.append({"name": name, "kind": kind, "lat": round(lat, 5), "lon": round(lon, 5)})

    def way(self, w):
        tags = w.tags
        hw = tags.get("highway")
        if hw not in WANTED_HW:
            return
        surf = tags.get("surface", "")
        is_dirt = surf in GRAVEL_SURF
        if hw == "unclassified" and not is_dirt:
            return  # keep unclassified only if explicitly gravel/unpaved for countryside rally routes
        if len(w.nodes) < 2:
            return
        pts = []
        any_in = False
        for nd in w.nodes:
            if not nd.location.valid():
                continue
            lat, lon = nd.location.lat, nd.location.lon
            if in_bbox(lat, lon):
                any_in = True
            pts.append((lon, lat))
        if not any_in or len(pts) < 2:
            return
        # ~40m simplification (~0.0004 deg)
        pts = rdp(pts, 0.0004)
        if len(pts) < 2:
            return
        self.roads.append({
            "name": tags.get("name") or tags.get("ref") or hw,
            "hw": hw,
            "dirt": is_dirt,
            "pts": [[round(p[0], 5), round(p[1], 5)] for p in pts],
        })


print("Extracting OSM roads & places...")
h = Extractor()
h.apply_file(PBF_PATH, locations=True)
print(f"Extracted {len(h.roads)} road ways, {len(h.places)} places")

with open(os.path.join(OUT_DIR, "osm_roads.json"), "w", encoding="utf-8") as f:
    json.dump(h.roads, f)
with open(os.path.join(OUT_DIR, "osm_places.json"), "w", encoding="utf-8") as f:
    json.dump(h.places, f, ensure_ascii=False, indent=2)
print("Saved osm_roads.json and osm_places.json")
