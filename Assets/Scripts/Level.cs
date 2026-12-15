using System.Collections.Generic;
using UnityEngine;

// Map layout of the first two regions (all fictional):
//   Port Lumen  - harbour city on a 100 m street grid, x 0..1000, z 0..1000, harbour plaza to the south.
//   Coral Highway - coast road from the city's east side, over a bridge across the bay, up the east coast.
// Roads, land and sea are always loaded (cheap). Buildings, trees and props are streamed per tile (TileStreamer).
public static class Level
{
    public static readonly Color Sky = new(0.62f, 0.80f, 0.95f);

    public static readonly Rect LandWest = new(-300f, -400f, 1950f, 1700f);   // x, z, width, depth
    public static readonly Rect LandEast = new(1950f, -400f, 950f, 1700f);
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

    // Dirt rally trail looping west of the city
    public static readonly Vector3[] Trail = { new(0, 0, 200), new(-150, 0, 300), new(-250, 0, 600), new(-150, 0, 900), new(0, 0, 1000) };

    public static List<Vector3> HighwayPath, TrailPath;
    static readonly Dictionary<Vector2Int, List<Vector3>> roadBuckets = new();

    public static bool OnLand(Vector3 p, float margin) =>
        Inside(LandWest, p, margin) || Inside(LandEast, p, margin);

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
        Material grass = mat(new Color(0.55f, 0.68f, 0.38f)), sand = mat(new Color(0.9f, 0.83f, 0.6f));
        Material asphalt = mat(new Color(0.2f, 0.2f, 0.22f)), plaza = mat(new Color(0.32f, 0.32f, 0.34f));
        Material paint = mat(new Color(0.95f, 0.95f, 0.9f)), dirt = mat(new Color(0.55f, 0.4f, 0.25f));
        Material concrete = mat(new Color(0.7f, 0.7f, 0.68f)), orange = mat(new Color(1f, 0.5f, 0.05f));

        // Land + beaches (beach = slightly lower, larger sand slab around each land mass)
        var ground = new MeshBuilder();
        foreach (Rect r in new[] { LandWest, LandEast })
        {
            ground.Box(new Vector3(r.center.x, -1f, r.center.y), new Vector3(r.width, 2f, r.height), Quaternion.identity, grass, true, Surfaces.Grass);
            ground.Box(new Vector3(r.center.x, -1.03f, r.center.y), new Vector3(r.width + 120f, 2f, r.height + 120f), Quaternion.identity, sand, true, Surfaces.Sand);
        }
        ground.Build("Ground", root, false);

        var sea = GameObject.CreatePrimitive(PrimitiveType.Plane);
        sea.name = "Sea";
        Object.DestroyImmediate(sea.GetComponent<Collider>());
        sea.transform.SetPositionAndRotation(new Vector3(1300f, -1.5f, 450f), Quaternion.identity);
        sea.transform.localScale = Vector3.one * 600f;
        sea.GetComponent<Renderer>().sharedMaterial = mat(new Color(0.15f, 0.45f, 0.7f));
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

        // Coral Highway: asphalt strip, centre dashes, bridge walls and pillars
        HighwayPath = SampleSpline(Highway, 14);
        Strip(roads, HighwayPath, 18f, asphalt, Surfaces.Asphalt);
        for (int i = 0; i < HighwayPath.Count - 1; i += 1)
        {
            Vector3 a = HighwayPath[i], b = HighwayPath[i + 1];
            Quaternion r = Quaternion.LookRotation(b - a);
            Vector3 mid = (a + b) * 0.5f;
            roads.Box(mid + Vector3.up * 0.025f, new Vector3(0.3f, 0.02f, Vector3.Distance(a, b) * 0.5f), r, paint);
            if (mid.y > 0.4f || !OnLand(mid, -5f)) // bridge
            {
                float len = Vector3.Distance(a, b) + 0.5f;
                roads.Box(mid + r * new Vector3(-9.3f, 0.45f, 0), new Vector3(0.5f, 1f, len), r, concrete, true);
                roads.Box(mid + r * new Vector3(9.3f, 0.45f, 0), new Vector3(0.5f, 1f, len), r, concrete, true);
                if (i % 2 == 0) roads.Box(new Vector3(mid.x, (mid.y - 2.2f) * 0.5f, mid.z), new Vector3(3f, mid.y + 1.8f, 3f), Quaternion.identity, concrete);
            }
        }
        TrailPath = SampleSpline(Trail, 10);
        Strip(roads, TrailPath, 10f, dirt, Surfaces.Dirt, -0.095f);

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
        foreach (var list in new[] { HighwayPath, TrailPath })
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

    static void Strip(MeshBuilder mb, List<Vector3> pts, float width, Material m, PhysicsMaterial surface, float y = -0.08f)
    {
        for (int i = 0; i < pts.Count - 1; i++)
        {
            Vector3 a = pts[i], b = pts[i + 1];
            // Top surface sits ~2 cm above the ground so wheels roll on it cleanly.
            mb.Box((a + b) * 0.5f + Vector3.up * y, new Vector3(width, 0.2f, Vector3.Distance(a, b) + 2f), Quaternion.LookRotation(b - a), m, true, surface);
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
