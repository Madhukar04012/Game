using System.Collections.Generic;
using UnityEngine;

// What stands on the land: the harbour city on a 100 m street grid (x 0..1000, z 0..1000, harbour plaza to its north
// at z < 0), and the highways, lakes and placed things read from Resources/World.bytes (baked by IslandBaker).
// Roads, land and sea are always loaded (cheap). Buildings and props are streamed per tile (TileStreamer).
public static class Level
{
    public static readonly Color Sky = new(0.62f, 0.80f, 0.95f);

    public static readonly Rect City = new(0f, 0f, 1000f, 1000f);
    public static readonly Rect Harbour = new(0f, -150f, 1000f, 150f);
    public const float Block = 100f, Street = 16f;

    public static readonly Vector3 SpawnPos = new(500f, 0.6f, -60f);
    public static readonly Bounds DriftArea = new(new Vector3(200f, 0f, -80f), new Vector3(80f, 8f, 80f));
    public static readonly Rect HQ = new(42f, -150f, 80f, 40f);

    // Danger jump: ramp on the harbour plaza heading +x. Speed trap: gantry at this highway sample.
    public static readonly Vector3 RampBase = new(763f, 0f, -85f);
    public const float RampLength = 15f;

    public static Road[] Roads;                 // 0 is the main highway: race, traffic, speed trap
    public static List<Lake> Lakes; public static List<Spot> Spots; public static int TrapIndex;
    public static List<Vector3> HighwayPath => Roads[0].coarse;
    public static Road Named(string name) => System.Array.Find(Roads, r => r.name == name);
    static readonly Dictionary<Vector2Int, List<Vector3>> roadBuckets = new();

    public static bool Inside(Rect r, Vector3 p, float margin = 0f) =>
        p.x > r.xMin + margin && p.x < r.xMax - margin && p.z > r.yMin + margin && p.z < r.yMax - margin;

    public static bool NearRoad(Vector3 p, float dist)
    {
        if (roadBuckets.TryGetValue(TileStreamer.TileOf(p), out var list))
            foreach (var s in list) if ((s - p).sqrMagnitude < dist * dist) return true;
        return false;
    }

    static readonly Dictionary<Vector2Int, List<(Road, Vector3)>> near = new(); // coarse road points in 64 m squares
    public static bool OtherRoad(Road self, Vector3 p, float dist)
    {
        if (near.Count == 0) foreach (var r in Roads) foreach (var q in r.path) { var k = new Vector2Int(Mathf.FloorToInt(q.x / 64f), Mathf.FloorToInt(q.z / 64f)); if (!near.TryGetValue(k, out var l)) near[k] = l = new(); l.Add((r, q)); }
        var c = new Vector2Int(Mathf.FloorToInt(p.x / 64f), Mathf.FloorToInt(p.z / 64f));
        for (int x = -1; x <= 1; x++) for (int z = -1; z <= 1; z++) if (near.TryGetValue(c + new Vector2Int(x, z), out var l)) foreach (var (r, q) in l) if (r != self && (q.x - p.x) * (q.x - p.x) + (q.z - p.z) * (q.z - p.z) < dist * dist) return true;
        return false;
    }

    public static readonly List<Material> LakeMats = new(); // DayNight keeps their sky colours up to date

    // Builds everything that is always loaded. Returns nothing; adds under root.
    public static void BuildStatic(Transform root, System.Func<Color, Material> mat)
    {
        Material Res(string n) => Resources.Load<Material>(n);
        Material asphalt = Res("AsphaltMat"), concrete = Res("ConcreteMat"), plaza = concrete;
        Material paint = mat(new Color(0.95f, 0.95f, 0.9f)), orange = mat(new Color(1f, 0.5f, 0.05f));

        WorldFile.Load(Resources.Load<TextAsset>("World").bytes, out Roads, out Lakes, out Spots, out int trap); TrapIndex = trap;
        Island.Parts = new Terrain[2];
        for (int i = 0; i < 2; i++)
        {
            var land = Object.Instantiate(Resources.Load<GameObject>("Island" + i), root);
            Island.Parts[i] = land.GetComponent<Terrain>();
            land.GetComponent<TerrainCollider>().sharedMaterial = Surfaces.Grass;
        }
        Island.Parts[0].SetNeighbors(null, Island.Parts[1], null, null); Island.Parts[1].SetNeighbors(null, null, null, Island.Parts[0]);
        new GameObject("Trees").AddComponent<TreeField>().Init(Island.Parts);

        var sea = GameObject.CreatePrimitive(PrimitiveType.Plane);
        sea.name = "Sea";
        Object.DestroyImmediate(sea.GetComponent<Collider>());
        sea.transform.SetPositionAndRotation(new Vector3(Island.Origin.x + Island.Size * 0.5f, Island.SeaY, Island.Origin.z + Island.Size), Quaternion.identity);
        sea.transform.localScale = Vector3.one * 4000f;
        sea.GetComponent<Renderer>().sharedMaterial = Res("WaterMat");
        sea.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        sea.transform.SetParent(root);
        foreach (var l in Lakes) // each lake: a flat sheet over its area; the water shader hides it where the depth map says land
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad); go.name = "Lake " + l.name; Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetPositionAndRotation(new Vector3(l.area.center.x, l.level, l.area.center.y), Quaternion.Euler(90f, 0f, 0f)); go.transform.localScale = new Vector3(l.area.width, l.area.height, 1f);
            var m = new Material(Res("WaterMat")); m.SetFloat("_Lake", 1f); m.SetColor("_Shallow", l.color); m.SetColor("_Deep", l.color * 0.35f); LakeMats.Add(m);
            go.GetComponent<Renderer>().sharedMaterial = m; go.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; go.transform.SetParent(root);
        }

        // City streets (N-S streets sit 1 cm lower than E-W ones so crossings don't flicker)
        var roads = new MeshBuilder();
        for (int i = 0; i <= 10; i++)
        {
            float c = i * Block;
            roads.Box(new Vector3(c, -0.09f, 500f), new Vector3(Street, 0.2f, 1000f + Street), Quaternion.identity, asphalt, true, Surfaces.Asphalt);
            roads.Box(new Vector3(500f, -0.08f, c), new Vector3(1000f + Street, 0.2f, Street), Quaternion.identity, asphalt, true, Surfaces.Asphalt);
        }
        // Harbour plaza, Crew HQ forecourt, drift pad
        roads.Box(new Vector3(Harbour.center.x, -0.085f, Harbour.center.y), new Vector3(Harbour.width + Street, 0.2f, Harbour.height), Quaternion.identity, plaza, true, Surfaces.Asphalt);
        PaintForecourt(root, paint, orange);
        Vector3 dc = DriftArea.center; float hx = DriftArea.extents.x, hz = DriftArea.extents.z;
        roads.Box(dc + new Vector3(0, -0.07f, 0), new Vector3(hx * 2, 0.2f, hz * 2), Quaternion.identity, mat(new Color(0.22f, 0.22f, 0.26f)), true, Surfaces.Asphalt);
        roads.Box(dc + new Vector3(0, 0.045f, hz), new Vector3(hx * 2, 0.02f, 1f), Quaternion.identity, orange);
        roads.Box(dc + new Vector3(0, 0.045f, -hz), new Vector3(hx * 2, 0.02f, 1f), Quaternion.identity, orange);
        roads.Box(dc + new Vector3(hx, 0.045f, 0), new Vector3(1f, 0.02f, hz * 2), Quaternion.identity, orange);
        roads.Box(dc + new Vector3(-hx, 0.045f, 0), new Vector3(1f, 0.02f, hz * 2), Quaternion.identity, orange);
        for (int i = 0; i < 4; i++)
            roads.Box(dc + new Vector3(i < 2 ? -hx : hx, 0.5f, i % 2 == 0 ? -hz : hz), new Vector3(0.7f, 1f, 0.7f), Quaternion.Euler(0, 45, 0), orange);

        // Roads: smooth ribbons that follow the land; walls and pillars where they cross water or valleys
        for (int r = 0; r < Roads.Length; r++)
        {
            var road = Roads[r]; var path = road.path;
            Ribbon(root, path, road.width, Res(road.dirt ? "DirtMat" : "RoadMat"), road.dirt ? Surfaces.Dirt : Surfaces.Asphalt, road.dirt ? 0.02f : 0.04f + Mathf.Max(0, 20 - r) * 0.004f); // main highways slightly above secondary/dirt crossings
            for (int i = 0; i < path.Count - 1; i++)
            {
                if (!road.bridge[i] && !road.bridge[i + 1]) continue;
                Vector3 a = path[i], b = path[i + 1], mid = (a + b) * 0.5f;
                Quaternion q = Quaternion.LookRotation(b - a);
                float len = Vector3.Distance(a, b) + 0.3f;
                roads.Box(mid + q * new Vector3(-9.3f, 0.35f, 0), new Vector3(0.5f, 1.2f, len), q, concrete, true);
                roads.Box(mid + q * new Vector3(9.3f, 0.35f, 0), new Vector3(0.5f, 1.2f, len), q, concrete, true);
                roads.Box(mid + q * new Vector3(0f, -0.75f, 0), new Vector3(18.6f, 1.2f, len), q, concrete);
                foreach (int end in new[] { road.bridge[i] ? 1 : -1, road.bridge[i + 1] ? 1 : -1 }) // wall ends: ramped down and turned out, so a car can't hit a blunt corner
                    if (end < 0) { float s = road.bridge[i] ? 1f : -1f; foreach (float side in new[] { -1f, 1f }) roads.Box(mid + q * new Vector3(side * 10.1f, 0.1f, s * (len * 0.5f + 3.6f)), new Vector3(0.5f, 1.2f, 8f), q * Quaternion.Euler(s * 5f, s * side * 12f, 0f), concrete, true); }
                float ground = Mathf.Max(Island.GroundY(mid), -25f) - 2f;
                if (i % 8 == 0 && mid.y - ground > 4f) roads.Box(new Vector3(mid.x, (mid.y - 1f + ground) * 0.5f, mid.z), new Vector3(3f, mid.y - 1f - ground, 3f), Quaternion.Euler(0f, q.eulerAngles.y, 0f), concrete);
            }
        }

        Quaternion rampRot = Quaternion.Euler(-11f, 90f, 0f);
        roads.Box(RampBase + rampRot * new Vector3(0f, -0.25f, RampLength * 0.5f), new Vector3(8f, 0.5f, RampLength), rampRot, orange, true, Surfaces.Asphalt);

        Vector3 tp = HighwayPath[TrapIndex];
        Quaternion tr = Quaternion.LookRotation(HighwayPath[TrapIndex + 1] - tp);
        Material blue = mat(new Color(0.1f, 0.4f, 1f));
        roads.Box(tp + tr * new Vector3(-9.6f, 3f, 0f), new Vector3(0.5f, 6f, 0.5f), tr, blue);
        roads.Box(tp + tr * new Vector3(9.6f, 3f, 0f), new Vector3(0.5f, 6f, 0.5f), tr, blue);
        roads.Box(tp + tr * new Vector3(0f, 6f, 0f), new Vector3(19.7f, 0.6f, 0.6f), tr, blue);
        roads.Build("Roads", root, false);

        // Crew HQ (Tide Runners garage)
        var hq = new MeshBuilder();
        Material teal = mat(new Color(0.12f, 0.34f, 0.35f)), glass = mat(new Color(0.15f, 0.2f, 0.28f));
        hq.Box(new Vector3(HQ.center.x, 6f, HQ.center.y - 5f), new Vector3(HQ.width, 12f, HQ.height - 10f), Quaternion.identity, teal, true);
        hq.Box(new Vector3(HQ.center.x, 3f, HQ.yMax - 9.8f), new Vector3(HQ.width - 20f, 5f, 0.4f), Quaternion.identity, glass);
        // Glazed service doors, a deep fascia and louvred upper workshop.
        float face = HQ.yMax - 10f;
        Material frame = mat(new Color(0.11f, 0.14f, 0.17f));
        hq.Box(new Vector3(HQ.center.x, 13f, face - 0.5f), new Vector3(40f, 3f, 1f), Quaternion.identity, frame);
        hq.Box(new Vector3(HQ.center.x, 6.1f, face + 2f), new Vector3(72f, 0.46f, 4.2f), Quaternion.identity, frame);
        hq.Box(new Vector3(HQ.center.x, 6f, face + 4.12f), new Vector3(72f, 0.15f, 0.12f), Quaternion.identity, orange);
        for (int seam = -39; seam <= 39; seam++)
            hq.Box(new Vector3(HQ.center.x + seam, 9.2f, face + 0.025f),
                new Vector3(0.055f, 5.55f, 0.095f), Quaternion.identity, frame);
        for (int bay = -3; bay <= 3; bay++)
        {
            float x = HQ.center.x + bay * 8.6f;
            for (int slat = 0; slat < 7; slat++)
                hq.Box(new Vector3(x, 0.28f + slat * 0.34f, face + 0.525f),
                    new Vector3(8.10f, 0.055f, 0.05f), Quaternion.identity, glass);
            for (int edge = -1; edge <= 1; edge += 2)
            {
                Vector3 foot = new(x + edge * 3.72f, 0f, face + 1.4f);
                hq.Cylinder(foot, 0.13f, 0.11f, 0.96f, 8, orange);
                hq.Cylinder(foot + Vector3.up * 0.67f, 0.125f, 0.124f, 0.13f, 8, paint);
            }
            hq.Box(new Vector3(x, 8.8f, face + 0.08f), new Vector3(7.85f, 3.2f, 0.3f), Quaternion.identity, glass);
            for (int k = -2; k <= 2; k++)
                hq.Box(new Vector3(x + k * 1.55f, 8.8f, face + 0.32f), new Vector3(0.09f, 3.3f, 0.32f), Quaternion.identity, frame);
            hq.Box(new Vector3(x, 1.3f, face + 0.44f), new Vector3(8.55f, 2.55f, 0.14f), Quaternion.identity, frame);
            for (int k = 0; k < 4; k++)
                hq.Box(new Vector3(x, 2.65f + k * 0.94f, face + 0.48f), new Vector3(8.55f, 0.095f, 0.15f), Quaternion.identity, paint);
            hq.Box(new Vector3(x - 4.3f, 3f, face + 0.46f), new Vector3(0.38f, 6f, 0.65f), Quaternion.identity, concrete);
        }
        var sign = new GameObject("Tide Runners lettering");
        sign.transform.SetParent(root, false);
        sign.transform.SetPositionAndRotation(new Vector3(HQ.center.x, 13f, face + 0.1f), Quaternion.Euler(0, 180, 0));
        var type = sign.AddComponent<TextMesh>();
        type.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        type.fontSize = 96; type.characterSize = 0.23f; type.anchor = TextAnchor.MiddleCenter;
        type.text = "T I D E   R U N N E R S    /    0 1";
        var ink = new Material(Res("SignMat"));
        ink.mainTexture = type.font.material.mainTexture;
        sign.GetComponent<MeshRenderer>().sharedMaterial = ink;
        hq.Build("CrewHQ", root);

        // Road sample buckets for "keep scenery off the roads" checks
        roadBuckets.Clear();
        foreach (var road in Roads)
            foreach (var s in road.coarse)
            {
                Vector2Int t = TileStreamer.TileOf(s);
                for (int dx = -1; dx <= 1; dx++)
                    for (int dz = -1; dz <= 1; dz++)
                    {
                        var k = new Vector2Int(t.x + dx, t.y + dz);
                        if (!roadBuckets.TryGetValue(k, out var l)) roadBuckets[k] = l = new List<Vector3>();
                        l.Add(s);
                    }
            }
    }

    // A short pit lane frames the first view and points toward the city.
    // One local mesh, two reused materials, no shadows or extra contact surfaces.
    static void PaintForecourt(Transform root, Material white, Material amber)
    {
        var marks = new MeshBuilder();
        void Stripe(float x, float z, float width, float length, float yaw, Material colour)
        {
            marks.Box(new Vector3(SpawnPos.x + x, 0.026f, SpawnPos.z + z),
                new Vector3(width, 0.008f, length), Quaternion.Euler(0f, yaw, 0f), colour);
        }
        for (int side = -1; side <= 1; side += 2)
        {
            Stripe(side * 5f, 7f, 0.16f, 70f, 0f, white);
            Stripe(side * 5.45f, 7f, 0.09f, 70f, 0f, amber);
            // Box markings for crew parking, with a clear service aisle.
            for (int row = 0; row < 2; row++)
            {
                float start = row * 32f - 23f;
                Stripe(side * 17f, start + 12f, 0.12f, 24f, 0f, white);
                for (int i = 0; i <= 8; i++)
                    Stripe(side * 14.2f, start + i * 3f, 5.4f, 0.11f, 0f, white);
            }
            for (int i = 0; i < 3; i++)
                Stripe(side * 0.85f, 17f + i * 4f, 0.34f, 2.15f, -side * 48f, amber);
            for (int i = 0; i < 5; i++)
                Stripe(side * 5f, 44f + i * 1.65f, 0.16f, 0.85f, 0f, white);
        }
        marks.Build("Crew HQ pit markings", root, false);
    }

    // Road mesh in pieces of 48 samples (so far pieces are culled), with sloping shoulders and a smooth collider.
    static void Ribbon(Transform root, List<Vector3> pts, float width, Material m, PhysicsMaterial surface, float lift)
    {
        float along = 0f;
        for (int start = 0; start < pts.Count - 1; start += 48)
        {
            int n = Mathf.Min(49, pts.Count - start);
            var v = new Vector3[n * 4]; var nr = new Vector3[n * 4]; var uv = new Vector2[n * 4]; var t = new List<int>();
            for (int i = 0; i < n; i++)
            {
                int k = start + i;
                Vector3 dir = pts[Mathf.Min(k + 1, pts.Count - 1)] - pts[Mathf.Max(k - 1, 0)];
                Vector3 right = Vector3.Cross(Vector3.up, dir).normalized, up = Vector3.Cross(dir, right).normalized;
                if (i > 0) along += Vector3.Distance(pts[k], pts[k - 1]);
                for (int s = 0; s < 4; s++)
                {
                    float side = s < 2 ? -1f : 1f; bool edge = s == 0 || s == 3;
                    v[i * 4 + s] = pts[k] + right * (side * (width * 0.5f + (edge ? 2.4f : 0f))) + Vector3.up * (edge ? -0.9f : lift);
                    nr[i * 4 + s] = edge ? (up + right * side * 0.4f).normalized : up;
                    uv[i * 4 + s] = new Vector2(s < 2 ? (edge ? -0.13f : 0f) : (edge ? 1.13f : 1f), along / 18f);
                }
                if (i == n - 1) continue;
                for (int s = 0; s < 3; s++) { int a = i * 4 + s; t.AddRange(new[] { a, a + 4, a + 1, a + 1, a + 4, a + 5 }); }
            }
            var mesh = new Mesh { name = "Road", vertices = v, normals = nr, uv = uv };
            mesh.SetTriangles(t, 0);
            mesh.RecalculateTangents();
            var go = new GameObject("Road", typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider));
            go.transform.SetParent(root, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.GetComponent<MeshRenderer>().sharedMaterial = m;
            go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.GetComponent<MeshCollider>().sharedMesh = mesh;
            go.GetComponent<MeshCollider>().sharedMaterial = surface;
        }
    }

    public static List<Vector3> SampleSpline(Vector3[] pts, int perSegment)
    {
        var outPts = new List<Vector3>();
        for (int i = 0; i < pts.Length - 1; i++)
        {
            Vector3 p0 = pts[Mathf.Max(i - 1, 0)], p1 = pts[i], p2 = pts[i + 1], p3 = pts[Mathf.Min(i + 2, pts.Length - 1)];
            for (int s = 0; s < perSegment; s++)
            {
                float t = s / (float)perSegment, t2 = t * t, t3 = t2 * t;
                outPts.Add(0.5f * (2f * p1 + (p2 - p0) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (3f * p1 - p0 - 3f * p2 + p3) * t3));
            }
        }
        outPts.Add(pts[^1]);
        return outPts;
    }
}
