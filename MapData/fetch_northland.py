import concurrent.futures as cf
import json
import math
import os
import sys
import urllib.parse
import urllib.request

out = sys.argv[1] if len(sys.argv) > 1 else "Northland"
os.makedirs(out, exist_ok=True)


def tile_xy(lat, lon, z):
    n = 2 ** z
    r = math.radians(lat)
    return (
        (lon + 180.0) / 360.0 * n,
        (1.0 - math.asinh(math.tan(r)) / math.pi) / 2.0 * n,
    )


jobs = set()
# Broad zoom-9 tiles covering Hamilton (-38.05) to Northland (-34.85), West Coast (173.3) to East Coast (175.6)
x0, y0 = tile_xy(-34.85, 173.30, 9)
x1, y1 = tile_xy(-38.05, 175.65, 9)
for x in range(int(x0), int(x1) + 1):
    for y in range(int(y0), int(y1) + 1):
        jobs.add((9, x, y))

# High-res zoom-11 tiles for the 4 Part-1 hubs + coastal/countryside corridors
hubs = dict(
    auckland=(-36.85, 174.76, 18),
    piha=(-36.95, 174.47, 10),
    hamilton=(-37.79, 175.28, 15),
    raglan=(-37.80, 174.87, 10),
    whangarei=(-35.73, 174.32, 16),
    kerikeri=(-35.23, 173.95, 18),
)
for _, (la, lo, w) in hubs.items():
    dla = w / 111.2
    dlo = w / (111.2 * math.cos(math.radians(la)))
    a = tile_xy(la + dla, lo - dlo, 11)
    b = tile_xy(la - dla, lo + dlo, 11)
    for x in range(int(a[0]), int(b[0]) + 1):
        for y in range(int(a[1]), int(b[1]) + 1):
            jobs.add((11, x, y))


def fetch_tile(job):
    z, x, y = job
    p = os.path.join(out, f"{z}_{x}_{y}.png")
    if not os.path.exists(p):
        u = f"https://s3.amazonaws.com/elevation-tiles-prod/terrarium/{z}/{x}/{y}.png"
        req = urllib.request.Request(u, headers={"User-Agent": "apex-coast-map/1.0"})
        d = urllib.request.urlopen(req, timeout=60).read()
        assert d[:4] == b"\x89PNG"
        with open(p, "wb") as f:
            f.write(d)
    return os.path.getsize(p)


with cf.ThreadPoolExecutor(8) as ex:
    sizes = list(ex.map(fetch_tile, sorted(jobs)))
print(f"Elevation: {len(sizes)} tiles, {sum(sizes)/1e6:.1f} MB")

# Real-world road routes via OSRM (OpenStreetMap)
routes_spec = dict(
    sh1_north=[
        (-37.787, 175.279),  # Hamilton
        (-37.260, 175.050),  # Mercer
        (-36.848, 174.763),  # Auckland CBD
        (-36.400, 174.664),  # Warkworth
        (-36.128, 174.525),  # Wellsford
        (-35.725, 174.323),  # Whangarei
        (-35.382, 174.066),  # Kawakawa
        (-35.228, 173.950),  # Kerikeri
    ],
    auckland_west=[
        (-36.848, 174.763),  # Auckland CBD
        (-36.935, 174.655),  # Titirangi
        (-36.953, 174.469),  # Piha Beach
        (-36.827, 174.426),  # Muriwai Beach
        (-36.679, 174.450),  # Helensville
        (-36.128, 174.525),  # Wellsford
    ],
    twin_coast_east=[
        (-36.848, 174.763),  # Auckland CBD
        (-36.585, 174.696),  # Orewa
        (-36.352, 174.716),  # Matakana
        (-36.126, 174.598),  # Mangawhai
        (-36.029, 174.496),  # Waipu Cove
        (-35.725, 174.323),  # Whangarei
        (-35.614, 174.534),  # Tutukaka
        (-35.282, 174.091),  # Paihia
        (-35.228, 173.950),  # Kerikeri
    ],
    waikato_gravel=[
        (-37.787, 175.279),  # Hamilton
        (-37.800, 174.872),  # Raglan
        (-37.392, 174.728),  # Port Waikato
        (-37.203, 174.904),  # Pukekohe
        (-36.992, 175.102),  # Clevedon
        (-36.848, 174.763),  # Auckland
    ],
    northland_gravel=[
        (-35.228, 173.950),  # Kerikeri
        (-35.215, 173.760),  # Puketi Forest
        (-35.195, 173.530),  # Mangamuka
        (-35.610, 173.545),  # Waipoua Forest
        (-35.933, 173.866),  # Dargaville
        (-35.725, 174.323),  # Whangarei
    ],
)

routes_out = {}
for k, pts in routes_spec.items():
    coords = ";".join(f"{lon},{lat}" for lat, lon in pts)
    u = f"https://router.project-osrm.org/route/v1/driving/{coords}?overview=simplified&geometries=geojson"
    try:
        req = urllib.request.Request(u, headers={"User-Agent": "apex-coast-map/1.0"})
        d = json.load(urllib.request.urlopen(req, timeout=90))
        c = d["routes"][0]["geometry"]["coordinates"]
        routes_out[k] = c
        print(f"Route {k}: {len(c)} points, {d['routes'][0]['distance']/1000:.1f} km")
    except Exception as e:
        print(f"Route {k} error: {e}")

with open(os.path.join(out, "routes.json"), "w", encoding="utf-8") as f:
    json.dump(routes_out, f)

# Real-world places (cities, towns, beaches, peaks) from OpenStreetMap Overpass API
overpass_query = """
[out:json][timeout:60];
(
  node["place"~"city|town"](-38.0,173.3,-34.9,175.6);
  node["natural"~"beach|peak"](-38.0,173.3,-34.9,175.6)["name"];
);
out body;
"""
try:
    data = urllib.parse.urlencode({"data": overpass_query}).encode("utf-8")
    req = urllib.request.Request(
        "https://overpass-api.de/api/interpreter",
        data=data,
        headers={"User-Agent": "apex-coast-map/1.0"},
    )
    resp = json.load(urllib.request.urlopen(req, timeout=90))
    places = []
    for el in resp.get("elements", []):
        tags = el.get("tags", {})
        name = tags.get("name")
        if not name:
            continue
        kind = tags.get("place") or tags.get("natural")
        places.append({"name": name, "kind": kind, "lat": el["lat"], "lon": el["lon"]})
    with open(os.path.join(out, "places.json"), "w", encoding="utf-8") as f:
        json.dump(places, f, ensure_ascii=False, indent=2)
    print(f"Places: {len(places)} OSM features saved")
except Exception as e:
    print(f"Overpass places error: {e}")
