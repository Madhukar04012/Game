using System.Collections.Generic;
using UnityEngine;

// Map layout of the first two regions (all fictional):
//   Port Lumen  - harbour city on a 100 m street grid, x 0..1000, z 0..1000, harbour plaza to the south.
//   Coral Highway - coast road from the city's east side, over a bridge across the bay, up the east coast.
//   Summit Road   - from the highway's end over the northern mountains and back down into the city.
// The land itself is the baked terrain (Island.cs, IslandBaker in the editor).
// Roads, land and sea are always loaded (cheap). Buildings, trees and props are streamed per tile (TileStreamer).
public static class Level
{
    public static readonly Color Sky = new(0.62f, 0.80f, 0.95f);

    public static readonly Rect City = new(0f, 0f, 1000f, 1000f);
    public static readonly Rect Harbour = new(0f, -150f, 1000f, 150f);
    public const float Block = 100f, Street = 16f;

    public static readonly Vector3 SpawnPos = new(500f, 0.6f, -60f);
    public static readonly Bounds DriftArea = new(new Vector3(200f, 0f, -80f), new Vector3(80f, 8f, 80f));
    public static readonly Rect HQ = new(460f, -150f, 80f, 40f);

    // Danger jump: ramp on the harbour plaza heading +x. Speed trap: gantry at this highway sample.
    public static readonly Vector3 RampBase = new(620f, 0f, -85f);
    public const float RampLength = 15f;
    public const int TrapIndex = 133;

    // Coral Highway control points (y = height: the bridge across the bay)
    public static readonly Vector3[] Highway =
    {
        new(1000, 0, 500), new(1200, 0, 450), new(1450, 0, 200), new(1590, 0, -40),
        new(1660, 6, -100), new(1800, 8, -110), new(1940, 6, -100), new(2030, 0, -40),
        new(2350, 0, 100), new(2600, 0, 400), new(2700, 0, 800), new(2550, 0, 1150),
    };

    // Heights of everything below follow the land (see Follow)
    public static readonly Vector3[] Summit =
    {
        new(2550, 0, 1150), new(2430, 0, 1420), new(2180, 0, 1620), new(1960, 0, 1830), new(1700, 0, 1760), new(1480, 0, 1940),
        new(1200, 0, 1860), new(980, 0, 1660), new(1040, 0, 1440), new(860, 0, 1280), new(800, 0, 1120), new(800, 0, 1000),
    };

    // Dirt rally trail looping west of the city
    public static readonly Vector3[] Trail = { new(0, 0, 200), new(-150, 0, 300), new(-250, 0, 600), new(-150, 0, 900), new(0, 0, 1000) };

    public static List<Vector3> HighwayPath, TrailPath, SummitPath;
    public static (List<Vector3> path, float width)[] Roads; // fine samples (~4.5 m) for meshes and terrain cutting
    static readonly Dictionary<Vector2Int, List<Vector3>> roadBuckets = new();

    public static void ComputePaths()
    {
        HighwayPath = SampleSpline(Highway, 14);
        Follow(HighwayPath, 42, 98);               // samples 42-98 are the bridge: keep their heights
        SummitPath = SampleSpline(Summit, 16);
        SummitPath[0] = HighwayPath[^1];
        Follow(SummitPath, -1, -1);
        TrailPath = SampleSpline(Trail, 10);
        Follow(TrailPath, -1, -1);
        Roads = new[] { (SampleSpline(HighwayPath.ToArray(), 4), 18f), (SampleSpline(SummitPath.ToArray(), 4), 18f), (SampleSpline(TrailPath.ToArray(), 4), 10f) };
    }

    // Road heights: follow the land, smoothed, never steeper than 10 %. Start, samples a..b and (if at 0) the end stay put.
    static void Follow(List<Vector3> p, int a, int b)
    {
        bool freeEnd = p == HighwayPath;
        bool Pinned(int i) => i == 0 || (i == p.Count - 1 && !freeEnd) || (i >= a && i <= b);
        for (int i = 0; i < p.Count; i++) if (!Pinned(i)) p[i] = new Vector3(p[i].x, Mathf.Max(1f, Island.Height(p[i].x, p[i].z)), p[i].z);
        for (int n = 0; n < 40; n++)
            for (int i = 1; i < p.Count; i++)
                if (!Pinned(i)) p[i] = new Vector3(p[i].x, (p[i - 1].y + p[i].y + p[Mathf.Min(i + 1, p.Count - 1)].y) / 3f, p[i].z);
        void Limit(int i, int j)
        {
            if (Pinned(i)) return;
            float max = 0.1f * Vector2.Distance(new Vector2(p[i].x, p[i].z), new Vector2(p[j].x, p[j].z));
            p[i] = new Vector3(p[i].x, Mathf.Clamp(p[i].y, p[j].y - max, p[j].y + max), p[i].z);
        }
        for (int n = 0; n < 3; n++)
        {
            for (int i = 1; i < p.Count; i++) Limit(i, i - 1);
            for (int i = p.Count - 2; i >= 0; i--) Limit(i, i + 1);
        }
    }

    // Far above the natural ground: built as a bridge instead of an embankment.
    public static bool IsBridge(Vector3 p) => Island.Height(p.x, p.z) < p.y - 5f;

    public static bool Inside(Rect r, Vector3 p, float margin = 0f) =>
        p.x > r.xMin + margin && p.x < r.xMax - margin && p.z > r.yMin + margin && p.z < r.yMax - margin;

    public static bool NearRoad(Vector3 p, float dist)
    {
        if (roadBuckets.TryGetValue(TileStreamer.TileOf(p), out var list))
            foreach (var s in list) if ((s - p).sqrMagnitude < dist * dist) return true;
        return false;
    }

    // Builds everything that is always loaded. Returns nothing; adds under root.
    public static void BuildStatic(Transform root, System.Func<Color, Material> mat)
    {
        Material Res(string n) => Resources.Load<Material>(n);
        Material asphalt = Res("AsphaltMat"), concrete = Res("ConcreteMat"), plaza = concrete;
        Material paint = mat(new Color(0.95f, 0.95f, 0.9f)), orange = mat(new Color(1f, 0.5f, 0.05f));

        var land = Object.Instantiate(Resources.Load<GameObject>("Island"), root);
        Island.Terrain = land.GetComponent<Terrain>();
        land.GetComponent<TerrainCollider>().sharedMaterial = Surfaces.Grass;

        var sea = GameObject.CreatePrimitive(PrimitiveType.Plane);
        sea.name = "Sea";
        Object.DestroyImmediate(sea.GetComponent<Collider>());
        sea.transform.SetPositionAndRotation(new Vector3(1300f, Island.SeaY, 1000f), Quaternion.identity);
        sea.transform.localScale = Vector3.one * 1600f;
        sea.GetComponent<Renderer>().sharedMaterial = Res("WaterMat");
        sea.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        sea.transform.SetParent(root);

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
        Vector3 dc = DriftArea.center; float hx = DriftArea.extents.x, hz = DriftArea.extents.z;
        roads.Box(dc + new Vector3(0, -0.07f, 0), new Vector3(hx * 2, 0.2f, hz * 2), Quaternion.identity, mat(new Color(0.22f, 0.22f, 0.26f)), true, Surfaces.Asphalt);
        roads.Box(dc + new Vector3(0, 0.045f, hz), new Vector3(hx * 2, 0.02f, 1f), Quaternion.identity, orange);
        roads.Box(dc + new Vector3(0, 0.045f, -hz), new Vector3(hx * 2, 0.02f, 1f), Quaternion.identity, orange);
        roads.Box(dc + new Vector3(hx, 0.045f, 0), new Vector3(1f, 0.02f, hz * 2), Quaternion.identity, orange);
        roads.Box(dc + new Vector3(-hx, 0.045f, 0), new Vector3(1f, 0.02f, hz * 2), Quaternion.identity, orange);
        for (int i = 0; i < 4; i++)
            roads.Box(dc + new Vector3(i < 2 ? -hx : hx, 0.5f, i % 2 == 0 ? -hz : hz), new Vector3(0.7f, 1f, 0.7f), Quaternion.Euler(0, 45, 0), orange);

        // Roads: smooth ribbons that follow the land; walls and pillars where they cross water or valleys
        ComputePaths();
        for (int r = 0; r < Roads.Length; r++)
        {
            var (path, width) = Roads[r];
            Ribbon(root, path, width, Res(r == 2 ? "DirtMat" : "RoadMat"), r == 2 ? Surfaces.Dirt : Surfaces.Asphalt);
            if (r == 2) continue;
            for (int i = 0; i < path.Count - 1; i++)
            {
                Vector3 a = path[i], b = path[i + 1], mid = (a + b) * 0.5f;
                if (!IsBridge(mid)) continue;
                Quaternion q = Quaternion.LookRotation(b - a);
                float len = Vector3.Distance(a, b) + 0.3f;
                roads.Box(mid + q * new Vector3(-9.3f, 0.35f, 0), new Vector3(0.5f, 1.2f, len), q, concrete, true);
                roads.Box(mid + q * new Vector3(9.3f, 0.35f, 0), new Vector3(0.5f, 1.2f, len), q, concrete, true);
                roads.Box(mid + q * new Vector3(0f, -0.75f, 0), new Vector3(18.6f, 1.2f, len), q, concrete);
                float ground = Mathf.Max(Island.Height(mid.x, mid.z), -25f) - 2f;
                if (i % 8 == 0) roads.Box(new Vector3(mid.x, (mid.y - 1f + ground) * 0.5f, mid.z), new Vector3(3f, mid.y - 1f - ground, 3f), Quaternion.Euler(0f, q.eulerAngles.y, 0f), concrete);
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
        Material teal = mat(new Color(0.17f, 0.7f, 0.64f)), glass = mat(new Color(0.15f, 0.2f, 0.28f));
        hq.Box(new Vector3(HQ.center.x, 6f, HQ.center.y - 5f), new Vector3(HQ.width, 12f, HQ.height - 10f), Quaternion.identity, teal, true);
        hq.Box(new Vector3(HQ.center.x, 3f, HQ.yMax - 9.8f), new Vector3(HQ.width - 20f, 5f, 0.4f), Quaternion.identity, glass);
        hq.Box(new Vector3(HQ.center.x, 13f, HQ.yMax - 10.5f), new Vector3(40f, 3f, 1f), Quaternion.identity, paint);
        hq.Build("CrewHQ", root);

        // Road sample buckets for "keep scenery off the roads" checks
        roadBuckets.Clear();
        foreach (var list in new[] { HighwayPath, TrailPath, SummitPath })
            foreach (var s in list)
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

    // Road mesh in pieces of 48 samples (so far pieces are culled), with sloping shoulders and a smooth collider.
    static void Ribbon(Transform root, List<Vector3> pts, float width, Material m, PhysicsMaterial surface)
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
                    v[i * 4 + s] = pts[k] + right * (side * (width * 0.5f + (edge ? 2.4f : 0f))) + Vector3.up * (edge ? -0.9f : 0.02f);
                    nr[i * 4 + s] = edge ? (up + right * side * 0.4f).normalized : up;
                    uv[i * 4 + s] = new Vector2(s < 2 ? (edge ? 0.02f : 0f) : (edge ? 0.98f : 1f), along / 18f);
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
