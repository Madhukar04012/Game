using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

// Lays the highways over the land from NzMap: cheapest route between real towns (gentle slopes, valley floors,
// close to the real highway line, bridges only where needed), then smoothed into drivable curves.
public static class RoadFinder
{
    const int NX = 512, NZ = 1024; const float C = Island.Size / NX; // 9 m
    class Plan { public string name; public float width = 18f, grade = 0.11f; public bool dirt, from, to; public string[] lines = { }; public Vector2[] via; } // from/to: joins an earlier road there

    static float[,] ground, line; static bool[,] wet, taken;
    static Vector2 P(double lat, double lon) => NzMap.Place(lat, lon);

    static Plan[] Plans() => new Plan[]
    {
        new() { name = "SH1 Northern Motorway", lines = new[] { "sh1_north" }, via = new[] { new Vector2(500, 1000), new(500, 1080), P(-36.400, 174.664), P(-36.128, 174.525), P(-35.725, 174.323), P(-35.382, 174.066), P(-35.228, 173.950) } },
        new() { name = "SH1 Southern Motorway", lines = new[] { "sh1_north" }, via = new[] { new Vector2(500, 0), new(500, -80), P(-37.260, 175.050), P(-37.787, 175.279) } },
    };

    public static Road[] Find()
    {
        ground = new float[NZ, NX]; line = new float[NZ, NX]; wet = new bool[NZ, NX]; taken = new bool[NZ, NX];
        for (int j = 0; j < NZ; j++)
            for (int i = 0; i < NX; i++)
            {
                float s = 0f; for (int a = 0; a < 4; a++) for (int b = 0; b < 4; b++) s += NzMap.Height[j * 4 + a, i * 4 + b];
                var w = World(i, j); int id = NzMap.WaterAt(w.x, w.y); wet[j, i] = id != 0; ground[j, i] = id != 0 ? NzMap.Level(id) + 6f : s / 16f;
            }
        var real = Json(File.ReadAllText("MapData/Northland/routes.json")); var roads = new List<Road>();
        foreach (var plan in Plans())
        {
            System.Array.Clear(line, 0, line.Length);
            foreach (var key in plan.lines)
                for (int k = 1; k < real[key].Count; k++)
                {
                    Vector2 a = P(real[key][k - 1].y, real[key][k - 1].x), b = P(real[key][k].y, real[key][k].x); if (Vector2.Distance(a, b) > 260f) continue; // jumped between a lens and the small map
                    for (float t = 0f; t <= 1f; t += 0.04f) { var (ci, cj) = Grid(Vector2.Lerp(a, b, t)); for (int y = -5; y <= 5; y++) for (int x = -5; x <= 5; x++) if (In(ci + x, cj + y)) line[cj + y, ci + x] = 1f; }
                }
            var via = plan.via.ToArray(); float y0 = 0.12f, y1 = float.NaN;
            if (plan.from) { var n = Nearest(roads, via[0]); via[0] = new(n.x, n.z); y0 = n.y; }
            if (plan.to) { var n = Nearest(roads, via[^1]); via[^1] = new(n.x, n.z); y1 = n.y; }
            if (plan.dirt) y1 = 0.12f;
            Block(roads, via[0], via[^1]);
            for (int k = plan.from ? 1 : 2; k < via.Length - (plan.to || plan.dirt ? 1 : 0); k++) via[k] = Dry(via[k]);
            Block(roads, via[0], via[^1]);
            var pts = new List<Vector2> { via[0] }; bool ok = true;
            for (int k = 1; k < via.Length && ok; k++)
            {
                if (!plan.from && k == 1 || plan.dirt && k == via.Length - 1) { for (int s = 1; s <= 8; s++) pts.Add(Vector2.Lerp(via[k - 1], via[k], s / 8f)); continue; } // straight out of the city street
                ok = Route(pts[^1], via[k], pts);
            }
            if (!ok) { Debug.LogError($"[NZ] no way through for {plan.name} after {pts.Count} points, at {pts[^1]}, stops {string.Join(" ", via)}"); continue; }
            var r = Shape(plan, pts, y0, y1); roads.Add(r);
            float len = 0f, sea = 0f, up = 0f; for (int i = 1; i < r.path.Count; i++) { float d = Vector3.Distance(r.path[i], r.path[i - 1]); len += d; if (r.bridge[i]) sea += d; up = Mathf.Max(up, r.path[i].y); }
            Debug.Log($"[NZ] {r.name}: {len:0} m, bridges {sea:0} m, highest {up:0} m, ends {r.path[^1]}; long bridges: {Spans(r)}");
        }
        LoadOsmRoads(roads);
        return roads.ToArray();
    }

    static void LoadOsmRoads(List<Road> roads)
    {
        const string path = "MapData/Northland/merged_roads.txt";
        if (!File.Exists(path)) return;
        float x0 = Island.Origin.x + 80f, x1 = Island.Origin.x + Island.Size - 80f;
        float z0 = Island.Origin.z + 80f, z1 = Island.Origin.z + Island.Length - 80f;
        bool InsideIsland(Vector2 p) => p.x > x0 && p.x < x1 && p.y > z0 && p.y < z1;
        bool InsideCbd(Vector2 p) => p.x > -25f && p.x < 1025f && p.y > -25f && p.y < 1025f;
        var spine = new List<Vector2>();
        foreach (var r in roads) foreach (var q in r.path) spine.Add(new Vector2(q.x, q.z));
        bool NearSpine(Vector2 p) { foreach (var s in spine) if ((s - p).sqrMagnitude < 85f * 85f) return true; return false; }
        int added = 0; float totalMeters = 0f;
        foreach (var line in File.ReadAllLines(path))
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            var cols = line.Split('|');
            if (cols.Length < 4) continue;
            string name = cols[0], tier = cols[1]; bool dirt = cols[2] == "1";
            float width = tier == "highway" ? 18f : tier == "primary" ? 15f : tier == "secondary" ? 13f : tier == "tertiary" ? 11f : 10f;
            var chunks = new List<List<Vector2>>();
            var cur = new List<Vector2>();
            foreach (var pair in cols[3].Split(';'))
            {
                var xy = pair.Split(',');
                if (xy.Length < 2) continue;
                float lon = float.Parse(xy[0], System.Globalization.CultureInfo.InvariantCulture);
                float lat = float.Parse(xy[1], System.Globalization.CultureInfo.InvariantCulture);
                Vector2 p = NzMap.Place(lat, lon);
                if (InsideIsland(p) && !InsideCbd(p) && !NearSpine(p)) cur.Add(p);
                else if (cur.Count > 1) { chunks.Add(cur); cur = new List<Vector2>(); }
                else cur.Clear();
            }
            if (cur.Count > 1) chunks.Add(cur);
            foreach (var raw in chunks)
            {
                float d = 0f; for (int i = 1; i < raw.Count; i++) d += Vector2.Distance(raw[i], raw[i - 1]);
                if (d < 80f) continue;
                var plan = new Plan { name = name, width = width, dirt = dirt, from = true, grade = 0.14f };
                var r = Shape(plan, raw, Natural(raw[0]), float.NaN);
                roads.Add(r);
                added++; totalMeters += d;
            }
        }
        Debug.Log($"[NZ] OSM network: {added} road segments, {totalMeters / 1000f:0.1} game km");
    }

    static Vector2 World(int i, int j) => new(Island.Origin.x + (i + 0.5f) * C, Island.Origin.z + (j + 0.5f) * C);
    static (int, int) Grid(Vector2 p) => (Mathf.Clamp((int)((p.x - Island.Origin.x) / C), 0, NX - 1), Mathf.Clamp((int)((p.y - Island.Origin.z) / C), 0, NZ - 1));
    static bool In(int i, int j) => i >= 0 && j >= 0 && i < NX && j < NZ;

    static Vector3 Nearest(List<Road> roads, Vector2 p)
    {
        Vector3 best = default; float bd = 1e9f;
        foreach (var r in roads) if (!r.dirt) foreach (var q in r.path) { float d = (new Vector2(q.x, q.z) - p).sqrMagnitude; if (d < bd) { bd = d; best = q; } }
        return best;
    }

    static string Spans(Road r) // where the long bridges are and how far above the ground
    {
        string o = ""; for (int i = 0; i < r.path.Count; i++) { if (!r.bridge[i]) continue; int a = i; float deep = 0f; while (i < r.path.Count && r.bridge[i]) { deep = Mathf.Max(deep, r.path[i].y - Natural(new(r.path[i].x, r.path[i].z))); i++; } if (i - a > 20) o += $"{(i - a) * 4.5f:0} m at ({r.path[(a + i) / 2].x:0},{r.path[(a + i) / 2].z:0}) up {deep:0} wet {NzMap.WaterAt(r.path[(a + i) / 2].x, r.path[(a + i) / 2].z)}; "; }
        return o;
    }

    static Vector2 Dry(Vector2 p) // nearest flat, dry spot
    {
        var (ci, cj) = Grid(p); Vector2 best = p; float bc = 1e9f;
        for (int y = -22; y <= 22; y++) for (int x = -22; x <= 22; x++)
            {
                int i = ci + x, j = cj + y; if (!In(i - 2, j - 2) || !In(i + 2, j + 2)) continue; var w = World(i, j); if (taken[j, i] || NzMap.Shore(w.x, w.y) < 32f) continue;
                float c = Mathf.Sqrt(x * x + y * y) + (Mathf.Abs(ground[j, i + 2] - ground[j, i - 2]) + Mathf.Abs(ground[j + 2, i] - ground[j - 2, i])) * 0.9f; if (c < bc) { bc = c; best = w; }
            }
        return best;
    }

    // Keep clear of the city and of roads already laid, except where this one starts and ends
    static void Block(List<Road> roads, Vector2 a, Vector2 b)
    {
        System.Array.Clear(taken, 0, taken.Length);
        for (int j = 0; j < NZ; j++) for (int i = 0; i < NX; i++) { var w = World(i, j); if (w.x > -45f && w.x < 1045f && w.y > -45f && w.y < 1045f) taken[j, i] = true; }
        foreach (var r in roads)
            foreach (var q in r.path)
            {
                var p = new Vector2(q.x, q.z); if (Vector2.Distance(p, a) < 110f || Vector2.Distance(p, b) < 110f) continue;
                var (ci, cj) = Grid(p); for (int y = -5; y <= 5; y++) for (int x = -5; x <= 5; x++) if (x * x + y * y <= 25 && In(ci + x, cj + y)) taken[cj + y, ci + x] = true;
            }
    }

    static bool Route(Vector2 from, Vector2 to, List<Vector2> outPts)
    {
        var (si, sj) = Grid(from); var (ti, tj) = Grid(to); int n = NX * NZ, start = sj * NX + si, goal = tj * NX + ti;
        if (start == goal) return true;
        var cost = new float[n]; System.Array.Fill(cost, 1e9f); var prev = new int[n]; var heap = new Heap(); cost[start] = 0f; prev[start] = -1; heap.Push(start, 0f);
        (int, int)[] dirs = { (1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (1, -1), (-1, 1), (-1, -1), (2, 1), (2, -1), (-2, 1), (-2, -1), (1, 2), (1, -2), (-1, 2), (-1, -2) };
        while (heap.Count > 0)
        {
            int c = heap.Pop(); if (c == goal) break; int ci = c % NX, cj = c / NX;
            foreach (var (dx, dy) in dirs)
            {
                int x = ci + dx, y = cj + dy; if (x < 3 || y < 3 || x >= NX - 3 || y >= NZ - 3 || taken[y, x]) continue;
                float d = C * Mathf.Sqrt(dx * dx + dy * dy), g = Mathf.Abs(ground[y, x] - ground[cj, ci]) / d, side = Mathf.Max(Mathf.Abs(ground[y, x + 2] - ground[y, x - 2]), Mathf.Abs(ground[y + 2, x] - ground[y - 2, x])) / (4f * C);
                float f = wet[y, x] ? 13f : 1f + Sq(g / 0.11f) * 1.6f + Sq(side / 0.3f) * 1.2f; if (line[y, x] > 0f) f *= 0.6f;
                int m = y * NX + x; float nc = cost[c] + d * f; if (nc >= cost[m]) continue;
                cost[m] = nc; prev[m] = c; heap.Push(m, nc + 0.6f * C * Mathf.Sqrt(Sq(x - ti) + Sq(y - tj)));
            }
        }
        if (cost[goal] > 1e8f) return false;
        var back = new List<Vector2>(); for (int c = goal; c != start && c >= 0; c = prev[c]) back.Add(World(c % NX, c / NX));
        back.Reverse(); back[^1] = to; outPts.AddRange(back); return true;
    }
    static float Sq(float v) => v * v;

    static List<Vector2> Even(List<Vector2> p, float step) // same line, evenly spaced points
    {
        float total = 0f; for (int i = 1; i < p.Count; i++) total += Vector2.Distance(p[i], p[i - 1]);
        int n = Mathf.Max(2, Mathf.RoundToInt(total / step)); var o = new List<Vector2> { p[0] }; float gone = 0f; int k = 1;
        for (int s = 1; s < n; s++)
        {
            float want = total * s / n;
            while (k < p.Count - 1 && gone + Vector2.Distance(p[k], p[k - 1]) < want) { gone += Vector2.Distance(p[k], p[k - 1]); k++; }
            o.Add(Vector2.Lerp(p[k - 1], p[k], (want - gone) / Mathf.Max(0.01f, Vector2.Distance(p[k], p[k - 1]))));
        }
        o.Add(p[^1]); return o;
    }

    static Road Shape(Plan plan, List<Vector2> raw, float y0, float y1)
    {
        var p = Even(raw, 9f); int keep = plan.from ? 0 : 6, last = p.Count - 1 - (plan.dirt ? 6 : 0);
        for (int n = 0; n < (plan.dirt ? 25 : 70); n++) { var q = new List<Vector2>(p); for (int i = keep + 1; i < last; i++) q[i] = (p[i - 1] + p[i] + p[i + 1]) / 3f; p = q; }
        for (int n = 0; n < 600; n++) // open up hairpins: no bend tighter than about 40 m, or the road folds onto itself
        {
            if (n % 10 == 0) { p = Even(p, 9f); last = p.Count - 1 - (plan.dirt ? 6 : 0); }
            var soft = new bool[p.Count]; bool any = false;
            for (int i = keep + 1; i < last; i++) if (Vector2.Angle(p[i] - p[i - 1], p[i + 1] - p[i]) > 12.5f) { any = true; for (int k = -5; k <= 5; k++) if (i + k > keep && i + k < last) soft[i + k] = true; }
            if (!any) break;
            var q = new List<Vector2>(p); for (int i = keep + 1; i < last; i++) if (soft[i]) q[i] = (p[i - 1] + p[i] + p[i + 1]) / 3f; p = q;
        }
        p = Even(p, 18f);
        var c = new List<Vector3>(); int m = p.Count; var goal = new float[m];
        for (int i = 0; i < m; i++)
        {
            int id = NzMap.WaterAt(p[i].x, p[i].y); float h = Natural(p[i]), lv = NzMap.Level(NzMap.NearWater(p[i].x, p[i].y));
            goal[i] = id != 0 ? NzMap.Level(id) + 7f : NzMap.Shore(p[i].x, p[i].y) < 40f ? Mathf.Max(h, lv + 2f) : h;
        }
        // Height: between the lowest and highest line that keeps the grade, nearer the lowest, so roads cut through hills more than they bridge dips
        bool Pin(int i) => (i < 3 && (!plan.from || i == 0)) || (i == m - 1 && !float.IsNaN(y1));
        for (int i = 0; i < m; i++) if (Pin(i)) goal[i] = i < 3 ? y0 : y1;
        float[] lowest = (float[])goal.Clone(), highest = (float[])goal.Clone();
        for (int i = 1; i < m; i++) { float d = plan.grade * Vector2.Distance(p[i], p[i - 1]); lowest[i] = Mathf.Min(lowest[i], lowest[i - 1] + d); highest[i] = Mathf.Max(highest[i], highest[i - 1] - d); }
        for (int i = m - 2; i >= 0; i--) { float d = plan.grade * Vector2.Distance(p[i], p[i + 1]); lowest[i] = Mathf.Min(lowest[i], lowest[i + 1] + d); highest[i] = Mathf.Max(highest[i], highest[i + 1] - d); }
        for (int i = 0; i < m; i++) c.Add(new Vector3(p[i].x, Mathf.Lerp(lowest[i], highest[i], 0.1f), p[i].y));
        float fall = 0f, left = 0f; for (int i = 0; i < m; i++) if (Pin(i)) { c[i] = new Vector3(c[i].x, goal[i], c[i].z); }
        for (int i = 1; i < m; i++) if (!Pin(i)) { fall = plan.grade * Vector2.Distance(p[i], p[i - 1]); c[i] = new Vector3(c[i].x, Mathf.Clamp(c[i].y, c[i - 1].y - fall, c[i - 1].y + fall), c[i].z); }
        for (int i = m - 2; i > 0; i--) if (!Pin(i)) { left = plan.grade * Vector2.Distance(p[i], p[i + 1]); c[i] = new Vector3(c[i].x, Mathf.Clamp(c[i].y, c[i + 1].y - left, c[i + 1].y + left), c[i].z); }
        for (int n = 0; n < 8; n++) for (int i = 1; i < m; i++) if (!Pin(i)) c[i] = new Vector3(c[i].x, (c[i - 1].y + c[i].y + c[Mathf.Min(i + 1, m - 1)].y) / 3f, c[i].z);

        var r = new Road { name = plan.name, width = plan.width, dirt = plan.dirt, coarse = c, path = Level.SampleSpline(c.ToArray(), 4) };
        r.bridge = new bool[r.path.Count];
        for (int i = 0; i < r.path.Count; i++) { var q = new Vector2(r.path[i].x, r.path[i].z); float h = Natural(q); r.bridge[i] = !plan.dirt && (h < r.path[i].y - 9f || (NzMap.WaterAt(q.x, q.y) != 0 && h < r.path[i].y - 3f)); }
        for (int i = 2; i < r.path.Count - 2; i++) if (!r.bridge[i] && r.bridge[i - 1] && (r.bridge[i + 1] || r.bridge[i + 2])) r.bridge[i] = true; // no gaps
        return r;
    }

    public static float Natural(Vector2 p)
    {
        float u = Mathf.Clamp((p.x - Island.Origin.x) / NzMap.Step, 0f, NzMap.W - 1.01f), v = Mathf.Clamp((p.y - Island.Origin.z) / NzMap.Step, 0f, NzMap.H - 1.01f); int i = (int)u, j = (int)v; u -= i; v -= j; var h = NzMap.Height;
        return Mathf.Lerp(Mathf.Lerp(h[j, i], h[j, i + 1], u), Mathf.Lerp(h[j + 1, i], h[j + 1, i + 1], u), v);
    }

    static Dictionary<string, List<Vector2>> Json(string s) // {"name": [[lon, lat], ...], ...}
    {
        var o = new Dictionary<string, List<Vector2>>();
        foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(s, "\"(\\w+)\":\\s*\\[(.*?)\\]\\]"))
        {
            var l = new List<Vector2>(); o[m.Groups[1].Value] = l; float F(string t) => float.Parse(t, System.Globalization.CultureInfo.InvariantCulture);
            foreach (System.Text.RegularExpressions.Match q in System.Text.RegularExpressions.Regex.Matches(m.Groups[2].Value, "(-?[\\d.]+),\\s*(-?[\\d.]+)")) l.Add(new Vector2(F(q.Groups[1].Value), F(q.Groups[2].Value)));
        }
        return o;
    }

    class Heap // smallest first
    {
        readonly List<(float k, int v)> a = new(); public int Count => a.Count;
        public void Push(int v, float k) { a.Add((k, v)); int i = a.Count - 1; while (i > 0 && a[(i - 1) / 2].k > a[i].k) { (a[i], a[(i - 1) / 2]) = (a[(i - 1) / 2], a[i]); i = (i - 1) / 2; } }
        public int Pop()
        {
            int v = a[0].v; a[0] = a[^1]; a.RemoveAt(a.Count - 1);
            for (int i = 0; ;) { int c = i * 2 + 1; if (c >= a.Count) break; if (c + 1 < a.Count && a[c + 1].k < a[c].k) c++; if (a[i].k <= a[c].k) break; (a[i], a[c]) = (a[c], a[i]); i = c; }
            return v;
        }
    }
}
