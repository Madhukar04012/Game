using System.Collections.Generic;
using UnityEngine;

// Builds the whole test level from primitives at startup: coastal ground + sea, a curvy
// sprint road with checkpoint gates, a drift zone, scenery, the car, camera, light and HUD.
// Placeholder art on purpose: swap for real models later without touching gameplay code.
public class World : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (FindAnyObjectByType<World>() == null) new GameObject("ApexCoast").AddComponent<World>();
    }

    static readonly Color Sky = new(0.62f, 0.80f, 0.95f);
    static readonly Vector3 SpawnPos = new(0f, 0.6f, -30f);

    // Sprint route control points (flat coast road, ~1 km)
    static readonly Vector3[] Route =
    {
        new(0, 0, -5), new(0, 0, 150), new(60, 0, 260), new(200, 0, 300),
        new(320, 0, 220), new(360, 0, 80), new(300, 0, -60), new(180, 0, -120),
    };

    static readonly Bounds DriftArea = new(new Vector3(-60f, 0f, -40f), new Vector3(60f, 8f, 60f));

    Material baseMat;
    readonly Dictionary<Color, Material> mats = new();
    Transform staticRoot;

    void Awake()
    {
        baseMat = Resources.Load<Material>("BaseMat");
        staticRoot = new GameObject("Static").transform;
        Screen.sleepTimeout = SleepTimeout.NeverSleep;

        // Light + ambient + fog
        var sun = new GameObject("Sun").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.intensity = 1.2f;
        sun.color = new Color(1f, 0.96f, 0.88f);
        sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
        RenderSettings.sun = sun;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = Sky;
        RenderSettings.ambientEquatorColor = new Color(0.55f, 0.6f, 0.6f);
        RenderSettings.ambientGroundColor = new Color(0.3f, 0.3f, 0.25f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = Sky;

        // Ground, sea, hub plaza
        Box("Ground", new Vector3(170f, -1f, 95f), new Vector3(560f, 2f, 530f), new Color(0.55f, 0.68f, 0.38f));
        Box("Beach", new Vector3(170f, -1.02f, 95f), new Vector3(600f, 2f, 570f), new Color(0.9f, 0.83f, 0.6f));
        var sea = GameObject.CreatePrimitive(PrimitiveType.Plane);
        sea.name = "Sea";
        DestroyImmediate(sea.GetComponent<Collider>());
        sea.transform.SetPositionAndRotation(new Vector3(170f, -1.5f, 95f), Quaternion.identity);
        sea.transform.localScale = Vector3.one * 300f;
        sea.GetComponent<Renderer>().sharedMaterial = Mat(new Color(0.15f, 0.45f, 0.7f));
        sea.transform.SetParent(staticRoot);
        Asphalt("Plaza", new Vector3(0f, 0f, -30f), new Vector3(44f, 0f, 34f), Quaternion.identity);

        // Road + checkpoints
        List<Vector3> path = SampleSpline(Route, 12);
        for (int i = 0; i < path.Count - 1; i++)
        {
            Vector3 a = path[i], b = path[i + 1];
            Asphalt("Road", (a + b) * 0.5f, new Vector3(14f, 0f, Vector3.Distance(a, b) + 2f), Quaternion.LookRotation(b - a));
        }

        var raceGo = new GameObject("Race");
        var race = raceGo.AddComponent<RaceManager>();
        var gateIdx = new List<int>();
        for (int i = 2; i < path.Count - 3; i += 10) gateIdx.Add(i);
        gateIdx.Add(path.Count - 2);
        race.checkpoints = new Checkpoint[gateIdx.Count];
        race.gateRenderers = new Renderer[gateIdx.Count][];
        for (int g = 0; g < gateIdx.Count; g++)
        {
            int i = gateIdx[g];
            race.checkpoints[g] = Gate(g, path[i], Quaternion.LookRotation(path[i + 1] - path[i]), race, out race.gateRenderers[g]);
        }

        // Drift zone: orange-edged asphalt pad with cones
        Asphalt("DriftPad", DriftArea.center, new Vector3(DriftArea.size.x, 0f, DriftArea.size.z), Quaternion.identity, new Color(0.25f, 0.25f, 0.28f));
        Color orange = new(1f, 0.5f, 0.05f);
        float hx = DriftArea.extents.x, hz = DriftArea.extents.z;
        Box("Edge", DriftArea.center + new Vector3(0, 0.04f, hz), new Vector3(hx * 2, 0.05f, 1f), orange, false);
        Box("Edge", DriftArea.center + new Vector3(0, 0.04f, -hz), new Vector3(hx * 2, 0.05f, 1f), orange, false);
        Box("Edge", DriftArea.center + new Vector3(hx, 0.04f, 0), new Vector3(1f, 0.05f, hz * 2), orange, false);
        Box("Edge", DriftArea.center + new Vector3(-hx, 0.04f, 0), new Vector3(1f, 0.05f, hz * 2), orange, false);
        for (int i = 0; i < 4; i++)
        {
            var cone = Prim(PrimitiveType.Capsule, "Cone", DriftArea.center + new Vector3(i < 2 ? -hx : hx, 0.5f, i % 2 == 0 ? -hz : hz), new Vector3(0.6f, 0.5f, 0.6f), orange, false);
            cone.transform.SetParent(staticRoot);
        }
        var zone = new GameObject("DriftZoneTrigger");
        zone.transform.position = DriftArea.center + Vector3.up * 3f;
        var zc = zone.AddComponent<BoxCollider>();
        zc.isTrigger = true;
        zc.size = new Vector3(DriftArea.size.x - 2f, 6f, DriftArea.size.z - 2f);
        zone.AddComponent<DriftZone>().race = race;

        // Scenery (thinned by quality tier)
        var decor = Scenery(path);

        // Car, camera, quality tiers, HUD
        CarController car = BuildCar();
        race.car = car;

        var camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
        camGo.tag = "MainCamera";
        var cam = camGo.GetComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Sky;
        cam.nearClipPlane = 0.3f;
        camGo.AddComponent<ChaseCamera>().car = car;

        var tiers = gameObject.AddComponent<TierManager>();
        tiers.cam = cam;
        tiers.sun = sun;
        tiers.decor = decor;
        tiers.Init();

        var ui = gameObject.AddComponent<GameUI>();
        ui.car = car; ui.race = race; ui.tiers = tiers;
        ui.Build();

        // Merge static scenery into a few big meshes: far fewer draw calls on weak GPUs.
        StaticBatchingUtility.Combine(staticRoot.gameObject);
    }

    CarController BuildCar()
    {
        var go = new GameObject("Kestrel GT");
        go.layer = 2; // Ignore Raycast, so the wheel rays never hit the car itself
        go.transform.SetPositionAndRotation(SpawnPos, Quaternion.identity);
        go.AddComponent<Rigidbody>();
        var col = go.AddComponent<BoxCollider>();
        col.center = new Vector3(0f, 0.6f, 0f);
        col.size = new Vector3(1.8f, 0.55f, 4.1f);
        var car = go.AddComponent<CarController>();

        Color paint = new(0.85f, 0.12f, 0.1f);
        Part(go, PrimitiveType.Cube, new Vector3(0f, 0.6f, 0f), new Vector3(1.8f, 0.5f, 4.1f), paint);
        Part(go, PrimitiveType.Cube, new Vector3(0f, 1.05f, -0.25f), new Vector3(1.5f, 0.45f, 2f), new Color(0.1f, 0.12f, 0.16f));
        Part(go, PrimitiveType.Cube, new Vector3(0f, 1.0f, -1.95f), new Vector3(1.7f, 0.08f, 0.35f), paint * 0.6f);
        Part(go, PrimitiveType.Cube, new Vector3(0f, 0.6f, 2.06f), new Vector3(1.4f, 0.12f, 0.02f), new Color(1f, 1f, 0.85f));

        for (int i = 0; i < 4; i++)
        {
            var pivot = new GameObject("Wheel" + i).transform;
            pivot.SetParent(go.transform, false);
            pivot.localPosition = CarController.Anchors[i];
            var tyre = Part(pivot.gameObject, PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.68f, 0.13f, 0.68f), new Color(0.08f, 0.08f, 0.08f));
            tyre.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            car.wheelVisuals[i] = pivot;
        }
        return car;
    }

    Checkpoint Gate(int index, Vector3 pos, Quaternion rot, RaceManager race, out Renderer[] rends)
    {
        var go = new GameObject("Gate" + index);
        go.transform.SetPositionAndRotation(pos, rot);
        var trig = go.AddComponent<BoxCollider>();
        trig.isTrigger = true;
        trig.center = new Vector3(0f, 3f, 0f);
        trig.size = new Vector3(18f, 6f, 2f);
        var cp = go.AddComponent<Checkpoint>();
        cp.index = index;
        cp.race = race;

        rends = new[]
        {
            Part(go, PrimitiveType.Cube, new Vector3(-8.5f, 3f, 0f), new Vector3(0.6f, 6f, 0.6f), Color.white).GetComponent<Renderer>(),
            Part(go, PrimitiveType.Cube, new Vector3(8.5f, 3f, 0f), new Vector3(0.6f, 6f, 0.6f), Color.white).GetComponent<Renderer>(),
            Part(go, PrimitiveType.Cube, new Vector3(0f, 6f, 0f), new Vector3(17.6f, 0.8f, 0.6f), Color.white).GetComponent<Renderer>(),
        };
        return cp;
    }

    List<GameObject> Scenery(List<Vector3> road)
    {
        var rng = new System.Random(7); // fixed seed: same level every launch
        var list = new List<GameObject>();
        for (int n = 0; n < 260 && list.Count < 160; n++)
        {
            var p = new Vector3(Range(rng, -100f, 440f), 0f, Range(rng, -160f, 350f));
            if (NearRoad(p, road, 18f) || DriftArea.Contains(p) || Vector3.Distance(p, new Vector3(0, 0, -30)) < 35f) continue;

            GameObject o;
            if (rng.NextDouble() < 0.55)
            {
                var size = new Vector3(Range(rng, 8f, 18f), Range(rng, 6f, 28f), Range(rng, 8f, 18f));
                var tint = Color.HSVToRGB((float)rng.NextDouble(), 0.25f, 0.95f);
                o = Box("Building", p + Vector3.up * size.y * 0.5f, size, tint);
            }
            else
            {
                o = Prim(PrimitiveType.Capsule, "Tree", p + Vector3.up * 3f, new Vector3(3f, 3f, 3f), new Color(0.2f, 0.5f, 0.22f), false);
                o.transform.SetParent(staticRoot);
            }
            list.Add(o);
        }
        return list;
    }

    // ---- helpers ----

    static float Range(System.Random r, float a, float b) => a + (float)r.NextDouble() * (b - a);

    static bool NearRoad(Vector3 p, List<Vector3> road, float dist)
    {
        foreach (var s in road) if ((s - p).sqrMagnitude < dist * dist) return true;
        return false;
    }

    static List<Vector3> SampleSpline(Vector3[] pts, int perSegment)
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

    void Asphalt(string name, Vector3 center, Vector3 size, Quaternion rot, Color? color = null)
    {
        // Top surface sits 2 cm above the ground so wheels roll on it cleanly.
        var o = Box(name, center + Vector3.up * -0.08f, new Vector3(size.x, 0.2f, size.z), color ?? new Color(0.18f, 0.18f, 0.2f));
        o.transform.rotation = rot;
    }

    GameObject Box(string name, Vector3 pos, Vector3 scale, Color c, bool collider = true)
    {
        var o = Prim(PrimitiveType.Cube, name, pos, scale, c, collider);
        o.transform.SetParent(staticRoot);
        return o;
    }

    GameObject Prim(PrimitiveType type, string name, Vector3 pos, Vector3 scale, Color c, bool collider)
    {
        var o = GameObject.CreatePrimitive(type);
        o.name = name;
        if (!collider) DestroyImmediate(o.GetComponent<Collider>());
        o.transform.position = pos;
        o.transform.localScale = scale;
        var r = o.GetComponent<Renderer>();
        r.sharedMaterial = Mat(c);
        r.shadowCastingMode = scale.y > 1f ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
        return o;
    }

    GameObject Part(GameObject parent, PrimitiveType type, Vector3 localPos, Vector3 scale, Color c)
    {
        var o = GameObject.CreatePrimitive(type);
        DestroyImmediate(o.GetComponent<Collider>());
        o.layer = parent.layer;
        o.transform.SetParent(parent.transform, false);
        o.transform.localPosition = localPos;
        o.transform.localScale = scale;
        o.GetComponent<Renderer>().sharedMaterial = Mat(c);
        return o;
    }

    Material Mat(Color c)
    {
        if (mats.TryGetValue(c, out var m)) return m;
        m = new Material(baseMat);
        m.SetColor("_BaseColor", c);
        mats[c] = m;
        return m;
    }
}
