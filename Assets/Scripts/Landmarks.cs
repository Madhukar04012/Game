using System.Collections.Generic;
using UnityEngine;

// Roadside detail and landmarks, built once at start as merged meshes on the Props layer. The camera hides that
// layer beyond a distance set per quality tier (TierManager), so cheap phones only pay for what is close.
// Big landmarks stay on the default layer and can be seen from far away.
public static class Landmarks
{
    public const int PropsLayer = 8;

    static System.Func<Color, Material> mat;
    static Material pool, glow, steel, dark, white, wood, concrete;

    public static void Build(Transform root, System.Func<Color, Material> m, Material glowMat)
    {
        mat = m; glow = glowMat; pool = Resources.Load<Material>("PoolMat"); concrete = Resources.Load<Material>("ConcreteMat");
        steel = mat(new Color(0.62f, 0.64f, 0.66f)); dark = mat(new Color(0.13f, 0.13f, 0.14f)); white = mat(new Color(0.93f, 0.93f, 0.92f)); wood = mat(new Color(0.46f, 0.33f, 0.22f));
        foreach (var r in Level.Roads) if (!r.dirt) RoadSide(root, r);
        Harbour(root);
        Wheel(root);
    }

    static void Props(GameObject go) { if (go) foreach (var t in go.GetComponentsInChildren<Transform>()) if (t == go.transform) t.gameObject.layer = PropsLayer; }

    // Short runs of post-and-rail fencing follow pasture contours. Reject
    // junctions, steep cuttings and bridges instead of blocking the road.
    static void Paddock(MeshBuilder mb, Road road, int first, int side)
    {
        var points = road.path;
        Vector3 last = default;
        bool linked = false;
        for (int k = first; k < Mathf.Min(first + 14, points.Count - 1); k++)
        {
            Vector3 lateral = Vector3.Cross(Vector3.up, points[k + 1] - points[k - 1]).normalized;
            Vector3 foot = points[k] + lateral * (side * (road.width * 0.5f + 7f));
            foot.y = Island.GroundY(foot);
            if (road.bridge[k] || foot.y < 0.6f || Mathf.Abs(foot.y - points[k].y) > 3f ||
                Level.Inside(Level.City, foot, -35f) || Level.OtherRoad(road, foot, 17f) ||
                Island.KindAt(foot) != Ground.Grass)
            {
                linked = false;
                continue;
            }
            Vector3 segment = foot - last;
            float span = segment.magnitude;
            if (linked && span > 0.3f && span < 13f && Mathf.Abs(segment.y) < 1.8f)
            {
                Quaternion q = Quaternion.LookRotation(segment);
                int bays = Mathf.CeilToInt(span / 3.5f);
                for (int post = 0; post < bays; post++)
                    mb.Box(last + segment * (post / (float)bays) + Vector3.up * 0.49f,
                        new Vector3(0.13f, 1.38f, 0.13f), q, wood);
                for (int rail = 0; rail < 2; rail++)
                    mb.Box((foot + last) * 0.5f + Vector3.up * (0.52f + 0.48f * rail),
                        new Vector3(0.075f, 0.135f, span + 0.04f), q, wood);
            }
            last = foot;
            linked = true;
        }
        if (linked) mb.Box(last + Vector3.up * 0.49f, new Vector3(0.13f, 1.38f, 0.13f), Quaternion.identity, wood);
    }

    // ---- along the roads ----
    static void RoadSide(Transform root, Road r)
    {
        var p = r.path; bool power = r.name is "Desert Road" or "Inland Scenic Route" or "Alpine Pacific Highway" or "Surf Highway";
        Material yellow = mat(new Color(0.98f, 0.76f, 0.08f)), red = mat(new Color(0.85f, 0.12f, 0.08f));
        var poles = new List<Vector3>();
        for (int start = 1; start < p.Count - 2; start += 48)
        {
            var mb = new MeshBuilder();
            for (int i = start; i < Mathf.Min(start + 48, p.Count - 2); i++)
            {
                Vector3 a = p[i], b = p[i + 1], mid = (a + b) * 0.5f;
                if (Level.Inside(Level.City, mid, -18f)) continue;
                Vector3 dir = (b - a).normalized, right = Vector3.Cross(Vector3.up, dir).normalized;
                Quaternion q = Quaternion.LookRotation(dir);
                bool bridge = r.bridge[i] || r.bridge[i + 1]; float len = Vector3.Distance(a, b);
                float bend = Vector3.SignedAngle(p[Mathf.Max(0, i - 4)] - p[Mathf.Max(0, i - 8)], p[Mathf.Min(p.Count - 1, i + 8)] - p[Mathf.Min(p.Count - 1, i + 4)], Vector3.up);
                foreach (float side in new[] { -1f, 1f })
                {
                    if (bridge) continue;
                    Vector3 edge = mid + right * side * 10f;
                    if (Level.OtherRoad(r, edge, 15f)) continue; // keep junctions open
                    bool drop = Island.GroundY(mid + right * side * 24f) < mid.y - 3f;
                    if (drop) // steel guard rail
                    {
                        mb.Box(edge + Vector3.up * 0.62f, new Vector3(0.07f, 0.3f, len + 0.15f), q, steel, true);
                        mb.Box(edge - right * side * 0.05f + Vector3.up * 0.62f, new Vector3(0.05f, 0.08f, len + 0.15f), q, white);
                        mb.Box(edge + right * side * 0.1f + Vector3.up * 0.2f, new Vector3(0.12f, 1f, 0.12f), q, steel);
                    }
                    else if (i % 6 == 0) // marker post with reflector
                    {
                        mb.Box(edge + Vector3.up * 0.4f, new Vector3(0.11f, 1.1f, 0.11f), q, white);
                        mb.Box(edge + Vector3.up * 0.78f, new Vector3(0.13f, 0.14f, 0.13f), q, side > 0f ? red : yellow);
                    }
                    if (Mathf.Abs(bend) > 14f && Mathf.Sign(bend) != side && i % 3 == 0) // arrow boards on the outside of bends
                    {
                        Vector3 at = edge + right * side * 1.4f + Vector3.up * 1.35f; float turn = Mathf.Sign(bend);
                        mb.Box(at + Vector3.down * 0.9f, new Vector3(0.1f, 1.8f, 0.1f), q, steel);
                        mb.Box(at, new Vector3(1.25f, 1.25f, 0.06f), q, dark);
                        foreach (float v in new[] { -1f, 1f })
                            mb.Box(at + q * new Vector3(0f, v * 0.25f, -0.045f), new Vector3(0.75f, 0.2f, 0.02f), q * Quaternion.Euler(0f, 0f, -v * turn * 45f), yellow);
                    }
                }
                if (i % 10 == 0 && !bridge && Level.Inside(Level.City, mid, -420f)) Lamp(mb, mid, right * (i % 20 == 0 ? 1f : -1f), q, 10.4f);
                if (bridge && i % 8 == 0) Lamp(mb, mid, right * (i % 16 == 0 ? 1f : -1f), q, 9.3f);
                if (power && i % 11 == 0 && !bridge && !Level.Inside(Level.City, mid, -420f)) poles.Add(mid - right * 14.5f);
            }
            if (r.name is "Inland Scenic Route" or "Alpine Pacific Highway" or "Surf Highway" or "Twin Coast Highway")
            {
                Paddock(mb, r, start, 1);
                Paddock(mb, r, start + 21, -1);
            }
            Props(mb.Build("Roadside", root));
        }
        // Power line along the mountain road: poles with crossarms, three sagging wires
        var line = new MeshBuilder();
        for (int i = 0; i < poles.Count; i++)
        {
            Vector3 foot = poles[i]; foot.y = Island.GroundY(foot); poles[i] = foot;
            line.Cylinder(foot + Vector3.down * 0.5f, 0.16f, 0.11f, 9.5f, 6, wood);
            Vector3 next = i + 1 < poles.Count ? poles[i + 1] : foot + (foot - poles[Mathf.Max(0, i - 1)]);
            Quaternion q = Quaternion.LookRotation(new Vector3(next.x - foot.x, 0f, next.z - foot.z) + Vector3.forward * 0.001f);
            line.Box(foot + Vector3.up * 8.4f, new Vector3(2.4f, 0.14f, 0.14f), q, wood);
            if (i == 0 || (poles[i] - poles[i - 1]).sqrMagnitude > 90f * 90f) continue;
            for (int w = -1; w <= 1; w++)
                for (int s = 0; s < 4; s++)
                {
                    Vector3 At(float t) => Vector3.Lerp(poles[i - 1], foot, t) + q * Vector3.right * w * 1.05f + Vector3.up * (8.55f - 1.3f * 4f * t * (1f - t));
                    Vector3 c = At(s / 4f), d = At((s + 1) / 4f);
                    line.Box((c + d) * 0.5f, new Vector3(0.035f, 0.035f, Vector3.Distance(c, d)), Quaternion.LookRotation(d - c), dark);
                }
        }
        Props(line.Build("Power line", root, false));
    }

    static void Lamp(MeshBuilder mb, Vector3 mid, Vector3 outward, Quaternion q, float off)
    {
        Vector3 foot = mid + outward * off;
        mb.Cylinder(foot, 0.13f, 0.08f, 8.5f, 6, steel);
        mb.Box(foot - outward * 1.3f + Vector3.up * 8.5f, new Vector3(2.8f, 0.1f, 0.12f), q, steel);
        mb.Box(foot - outward * 2.5f + Vector3.up * 8.42f, new Vector3(1f, 0.1f, 0.34f), q, glow);
        mb.Patch(mid + outward * (off - 4f) + Vector3.up * 0.07f, 19f, q, pool);
    }

    // ---- harbour: container yard, cranes, marina ----
    static void Harbour(Transform root)
    {
        var rng = new System.Random(12); float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        Color[] paints = { new(0.75f, 0.2f, 0.12f), new(0.1f, 0.35f, 0.6f), new(0.15f, 0.5f, 0.35f), new(0.9f, 0.55f, 0.1f), new(0.85f, 0.85f, 0.83f), new(0.35f, 0.2f, 0.45f) };
        var yard = new MeshBuilder();
        foreach (float x0 in new[] { 262f, 886f })
            for (int row = 0; row < 3; row++)
                for (int col = 0; col < (x0 < 500f ? 12 : 7); col++)
                {
                    // Keep the Southwestern Motorway clear through the freight yard.
                    if (x0 < 500f && col >= 4 && col <= 10) continue;
                    int high = rng.Next(0, 4);
                    for (int k = 0; k < high; k++)
                    {
                        Vector3 at = new(x0 + col * 14f, 1.3f + k * 2.6f, -139f + row * 8f); Material c = mat(paints[rng.Next(paints.Length)]);
                        yard.Box(at, new Vector3(12.2f, 2.58f, 2.45f), Quaternion.identity, c, k == 0);
                        for (int r = -5; r <= 5; r += 2) // ribs
                            yard.Box(at + new Vector3(r * 1.05f, 0f, 0f), new Vector3(0.14f, 2.3f, 2.55f), Quaternion.identity, c);
                    }
                }
        yard.Build("Containers", root);

        var big = new MeshBuilder(); Material craneRed = mat(new Color(0.82f, 0.22f, 0.12f));
        foreach (float x in new[] { 284f, 442f, 930f })
        {
            foreach (float dx in new[] { -8f, 8f })
            {
                foreach (float dz in new[] { -147f, -127f }) big.Box(new Vector3(x + dx, 16f, dz), new Vector3(1.3f, 32f, 1.3f), Quaternion.identity, craneRed, true);
                big.Box(new Vector3(x + dx, 12f, -137f), new Vector3(1f, 1.2f, 20f), Quaternion.identity, craneRed);
                big.Box(new Vector3(x + dx, 20f, -137f), new Vector3(0.7f, 0.7f, 26f), Quaternion.Euler(38f, 0f, 0f), craneRed);
                big.Box(new Vector3(x + dx * 0.35f, 33f, -160f), new Vector3(1f, 1.8f, 78f), Quaternion.identity, craneRed);
            }
            big.Box(new Vector3(x, 32f, -147f), new Vector3(17f, 1.5f, 1.5f), Quaternion.identity, craneRed); big.Box(new Vector3(x, 32f, -127f), new Vector3(17f, 1.5f, 1.5f), Quaternion.identity, craneRed);
            big.Box(new Vector3(x, 42f, -145f), new Vector3(1.2f, 18f, 1.2f), Quaternion.identity, craneRed);
            big.Box(new Vector3(x, 41.5f, -170f), new Vector3(0.3f, 0.3f, 53f), Quaternion.Euler(-18f, 0f, 0f), dark);
            big.Box(new Vector3(x, 30.5f, -152f), new Vector3(4f, 3f, 5f), Quaternion.identity, white); big.Box(new Vector3(x, 51.5f, -145f), Vector3.one * 0.8f, Quaternion.identity, glow);
        }
        // Cargo ship alongside the quay
        Material hull = mat(new Color(0.12f, 0.2f, 0.32f));
        big.Box(new Vector3(345f, 1.5f, -176f), new Vector3(130f, 9f, 24f), Quaternion.identity, hull, true);
        big.Box(new Vector3(414f, 2.2f, -176f), new Vector3(17f, 8f, 17f), Quaternion.Euler(0f, 45f, 0f), hull);
        big.Box(new Vector3(345f, -1.2f, -176f), new Vector3(130.4f, 1.4f, 24.4f), Quaternion.identity, mat(new Color(0.6f, 0.12f, 0.1f)));
        big.Box(new Vector3(291f, 14f, -176f), new Vector3(14f, 17f, 20f), Quaternion.identity, white); big.Box(new Vector3(291f, 20f, -176f), new Vector3(14.4f, 2f, 20.4f), Quaternion.identity, glow);
        for (int c = 0; c < 7; c++)
            for (int r = 0; r < 3; r++)
                for (int k = rng.Next(1, 4); k > 0; k--) big.Box(new Vector3(312f + c * 13.5f, 4.7f + k * 2.6f, -184f + r * 8f), new Vector3(12.2f, 2.58f, 7.4f), Quaternion.identity, mat(paints[rng.Next(paints.Length)]));
        big.Build("Harbour", root);

        // Marina: two wooden piers with moored boats
        var marina = new MeshBuilder();
        foreach (float x in new[] { 690f, 780f })
        {
            marina.Box(new Vector3(x, -0.15f, -225f), new Vector3(5f, 0.3f, 150f), Quaternion.identity, wood, true, Surfaces.Dirt);
            for (float z = -160f; z > -300f; z -= 12f) foreach (float s in new[] { -2.4f, 2.4f }) marina.Cylinder(new Vector3(x + s, -14f, z), 0.2f, 0.2f, 15f, 6, wood);
            for (float z = -170f; z > -295f; z -= 13f)
                foreach (float s in new[] { -1f, 1f })
                    if (rng.Next(4) > 0) Boat(marina, new Vector3(x + s * R(9f, 10f), Island.SeaY, z), 90f * s, rng.Next(2) == 0, R(0.8f, 1.15f));
        }
        marina.Build("Marina", root);
    }

    public static void Boat(MeshBuilder mb, Vector3 at, float yaw, bool sail, float s)
    {
        Quaternion q = Quaternion.Euler(0f, yaw, 0f);
        Vector3 P(float x, float y, float z) => at + q * (new Vector3(x, y, z) * s);
        mb.Box(P(0f, 0.45f, -0.8f), new Vector3(2.9f, 1.3f, 7f) * s, q, white);
        mb.Box(P(0f, 0.5f, 2.7f), new Vector3(2.05f, 1.2f, 2.05f) * s, q * Quaternion.Euler(0f, 45f, 0f), white); // pointed bow
        mb.Box(P(0f, 1.12f, -0.8f), new Vector3(2.5f, 0.08f, 6.6f) * s, q, wood);
        mb.Box(P(0f, 1.6f, 0f), new Vector3(1.9f, 1f, 2.8f) * s, q, white); mb.Box(P(0f, 1.75f, 0f), new Vector3(1.95f, 0.4f, 2.5f) * s, q, dark);
        if (!sail) return;
        mb.Cylinder(P(0f, 1f, 1.2f), 0.08f * s, 0.05f * s, 10f * s, 5, steel);
        for (int i = 0; i < 6; i++) mb.Box(P(0f, 3.4f + i * 1.15f, 1.05f - (3.4f - i * 0.56f) * 0.5f), new Vector3(0.05f, 1.15f, 3.4f - i * 0.56f) * s, q, white); // main sail in steps
    }

    // ---- big wheel on the harbour front ----
    static void Wheel(Transform root)
    {
        var frame = new MeshBuilder(); var hub = new Vector3(80f, 34f, -70f);
        foreach (float z in new[] { -5f, 5f })
            foreach (float a in new[] { -18f, 18f })
                frame.Box(hub + new Vector3(Mathf.Sin(a * Mathf.Deg2Rad) * 17.5f, -17f, z), new Vector3(1f, 36f, 1f), Quaternion.Euler(0f, 0f, a), white, true);
        frame.Box(hub, new Vector3(1.6f, 1.6f, 12f), Quaternion.identity, steel);
        frame.Build("Wheel frame", root);

        var mb = new MeshBuilder(); const int n = 24; const float r = 30f;
        for (int i = 0; i < n; i++)
        {
            float a = i * 360f / n; Quaternion q = Quaternion.Euler(0f, 0f, a); float seg = 2f * r * Mathf.Sin(Mathf.PI / n) + 0.1f;
            foreach (float z in new[] { -2.5f, 2.5f })
            {
                mb.Box(q * new Vector3(0f, r * 0.5f, z), new Vector3(0.16f, r, 0.16f), q, steel);
                Quaternion h = Quaternion.Euler(0f, 0f, a + 180f / n);
                mb.Box(h * new Vector3(0f, r * Mathf.Cos(Mathf.PI / n), z), new Vector3(seg, 0.4f, 0.4f), h, white);
                mb.Box(h * new Vector3(0f, r * Mathf.Cos(Mathf.PI / n) + 0.3f, z), new Vector3(seg * 0.8f, 0.14f, 0.2f), h, glow);
            }
            mb.Box(q * new Vector3(0f, r + 0.4f, 0f), new Vector3(2.2f, 2.2f, 3.2f), q, mat(Color.HSVToRGB(i / (float)n, 0.65f, 0.9f)));
        }
        var go = mb.Build("Big wheel", root);
        go.isStatic = false; go.transform.position = hub; go.AddComponent<Spin>();
    }

    // ---- coast (placed by Places) ----
    public static void Lighthouse(Transform root, Vector3 p)
    {
        p.y = Mathf.Max(Island.GroundY(p), 0f); var mb = new MeshBuilder(); Material red = mat(new Color(0.8f, 0.13f, 0.1f));
        mb.Cylinder(p + Vector3.down * 3f, 9f, 8f, 4.5f, 12, concrete, true);
        for (int i = 0; i < 6; i++) mb.Cylinder(p + Vector3.up * (1.5f + i * 4.5f), 3.6f - i * 0.25f, 3.35f - i * 0.25f, 4.5f, 16, i % 2 == 0 ? white : red);
        Vector3 top = p + Vector3.up * 28.5f;
        mb.Cylinder(top, 3.2f, 3.2f, 0.4f, 16, dark); mb.Cylinder(top + Vector3.up * 0.4f, 1.5f, 1.5f, 2.6f, 12, glow); mb.Cylinder(top + Vector3.up * 3f, 2.1f, 0.1f, 1.8f, 16, red);
        for (int i = 0; i < 12; i++) { Quaternion q = Quaternion.Euler(0f, i * 30f, 0f); mb.Box(top + q * new Vector3(0f, 0.9f, 3.1f), new Vector3(1.6f, 0.08f, 0.08f), q, steel); mb.Box(top + q * new Vector3(0f, 0.6f, 3.1f), new Vector3(0.07f, 0.9f, 0.07f), q, steel); }
        mb.Box(p + new Vector3(9f, 1.5f, 3f), new Vector3(8f, 5f, 6f), Quaternion.identity, white, true); mb.Box(p + new Vector3(9f, 4.2f, 3f), new Vector3(9f, 0.4f, 7f), Quaternion.identity, red);
        mb.Build("Lighthouse", root);
    }
}

public class Spin : MonoBehaviour
{
    void Update() => transform.Rotate(0f, 0f, 3f * Time.deltaTime);
}
