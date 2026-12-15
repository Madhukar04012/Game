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
    public static readonly Vector3 SpawnPos = new(0f, 0.6f, -30f);

    // Sprint route control points (flat coast road, ~1 km)
    static readonly Vector3[] Route =
    {
        new(0, 0, -5), new(0, 0, 150), new(60, 0, 260), new(200, 0, 300),
        new(320, 0, 220), new(360, 0, 80), new(300, 0, -60), new(180, 0, -120),
    };

    static readonly Vector3[] Trail = { new(-25, 0, -12), new(-75, 0, 60), new(-60, 0, 150), new(-15, 0, 205) };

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
        Box("Ground", new Vector3(170f, -1f, 95f), new Vector3(560f, 2f, 530f), new Color(0.55f, 0.68f, 0.38f)).GetComponent<Collider>().sharedMaterial = Surfaces.Grass;
        Box("Beach", new Vector3(170f, -1.02f, 95f), new Vector3(600f, 2f, 570f), new Color(0.9f, 0.83f, 0.6f)).GetComponent<Collider>().sharedMaterial = Surfaces.Sand;
        var sea = GameObject.CreatePrimitive(PrimitiveType.Plane);
        sea.name = "Sea";
        DestroyImmediate(sea.GetComponent<Collider>());
        sea.transform.SetPositionAndRotation(new Vector3(170f, -1.5f, 95f), Quaternion.identity);
        sea.transform.localScale = Vector3.one * 300f;
        sea.GetComponent<Renderer>().sharedMaterial = Mat(new Color(0.15f, 0.45f, 0.7f));
        sea.transform.SetParent(staticRoot);
        Asphalt("Plaza", new Vector3(0f, 0f, -30f), new Vector3(44f, 0f, 34f), Quaternion.identity);

        // Road + checkpoints, and a dirt rally trail off the plaza
        List<Vector3> path = SampleSpline(Route, 12);
        RoadStrip(path, 14f, null, Surfaces.Asphalt);
        List<Vector3> trail = SampleSpline(Trail, 10);
        RoadStrip(trail, 9f, new Color(0.55f, 0.4f, 0.25f), Surfaces.Dirt);
        path.AddRange(trail); // keep scenery off the trail too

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

        // Camera, car, quality tiers, HUD
        I = this;
        this.race = race;
        specs = Resources.LoadAll<CarSpec>("Cars");
        System.Array.Sort(specs, (a, b) => string.CompareOrdinal(a.name, b.name));

        var camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
        camGo.tag = "MainCamera";
        var cam = camGo.GetComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Sky;
        cam.nearClipPlane = 0.3f;
        chase = camGo.AddComponent<ChaseCamera>();
        SpawnCar(GameSettings.Car);

        var tiers = gameObject.AddComponent<TierManager>();
        tiers.cam = cam;
        tiers.sun = sun;
        tiers.decor = decor;
        tiers.Init();

        var ui = gameObject.AddComponent<GameUI>();
        ui.race = race; ui.tiers = tiers;
        ui.Build();

        // Merge static scenery into a few big meshes: far fewer draw calls on weak GPUs.
        StaticBatchingUtility.Combine(staticRoot.gameObject);
        AutoTest.StartIfRequested(gameObject);
    }

    // ---- cars ----

    public static World I { get; private set; }
    public CarSpec[] specs;
    public CarController Car { get; private set; }
    public System.Action<CarController> CarChanged;
    RaceManager race;
    ChaseCamera chase;

    // Swap to another car where the current one stands (or at the spawn on first call).
    public void SpawnCar(int index)
    {
        index = Mathf.Clamp(index, 0, specs.Length - 1);
        GameSettings.Car = index;
        Vector3 pos = SpawnPos;
        Quaternion rot = Quaternion.identity;
        Vector3 rPos = SpawnPos;
        Quaternion rRot = Quaternion.identity;
        if (Car)
        {
            pos = Car.transform.position + Vector3.up * 0.5f;
            rot = Quaternion.LookRotation(Vector3.ProjectOnPlane(Car.transform.forward, Vector3.up));
            rPos = Car.respawnPos; rRot = Car.respawnRot;
            Destroy(Car.gameObject);
        }
        Car = BuildCar(specs[index], pos, rot);
        Car.SetRespawn(rPos, rRot);
        Car.assists = GameSettings.Assists;
        race.car = Car;
        chase.car = Car;
        CarChanged?.Invoke(Car);
    }

    CarController BuildCar(CarSpec s, Vector3 pos, Quaternion rot)
    {
        var go = new GameObject(s.displayName);
        go.layer = 2; // Ignore Raycast, so the wheel rays never hit the car itself
        go.transform.SetPositionAndRotation(pos, rot);
        go.AddComponent<Rigidbody>();
        var car = go.AddComponent<CarController>();
        car.Init(s);

        float len0 = s.frontAxle - s.rearAxle + 1.4f, wid0 = s.halfTrack * 2f + 0.2f, mid0 = (s.frontAxle + s.rearAxle) * 0.5f;
        if (s.model)
        {
            // Real model: its origin is on the ground at mid-wheelbase, so drop it by the resting ride height.
            var m = Instantiate(s.model, go.transform, false);
            m.transform.localPosition = new Vector3(0f, 0.3f - (s.restLength - 0.08f) - s.wheelRadius, mid0);
            string[] wn = { "Wheel_FL", "Wheel_FR", "Wheel_RL", "Wheel_RR" };
            for (int i = 0; i < 4; i++)
            {
                Transform w = m.transform.Find(wn[i]);
                w.SetParent(go.transform, true); // CarController moves wheels in car space
                car.wheelVisuals[i] = w;
            }
            var mc = go.AddComponent<BoxCollider>();
            mc.center = new Vector3(0f, 0.6f, mid0);
            mc.size = new Vector3(wid0, 0.55f, len0);
            AddBlob(go, wid0, len0);
            return car;
        }

        // Placeholder bodies: one shape per body style, sized from the axles.
        float len = s.frontAxle - s.rearAxle + 1.4f, wid = s.halfTrack * 2f + 0.2f, mid = (s.frontAxle + s.rearAxle) * 0.5f;
        Color glass = new(0.1f, 0.12f, 0.16f), trim = s.paint * 0.55f;
        float bodyH = s.body == CarSpec.Body.Hatch ? 0.6f : 0.5f;
        var col = go.AddComponent<BoxCollider>();
        col.center = new Vector3(0f, 0.6f, mid);
        col.size = new Vector3(wid, 0.55f, len);
        Part(go, PrimitiveType.Cube, new Vector3(0f, 0.6f, mid), new Vector3(wid, bodyH, len), s.paint);
        switch (s.body)
        {
            case CarSpec.Body.Hatch: // tall glasshouse running to the back
                Part(go, PrimitiveType.Cube, new Vector3(0f, 1.15f, mid - 0.35f), new Vector3(wid - 0.15f, 0.55f, len * 0.55f), glass);
                break;
            case CarSpec.Body.Coupe: // low cabin + wing
                Part(go, PrimitiveType.Cube, new Vector3(0f, 1.05f, mid - 0.25f), new Vector3(wid - 0.3f, 0.45f, len * 0.48f), glass);
                Part(go, PrimitiveType.Cube, new Vector3(0f, 1.0f, s.rearAxle - 0.65f), new Vector3(wid - 0.1f, 0.08f, 0.35f), trim);
                break;
            case CarSpec.Body.Muscle: // long hood with a scoop, short cabin set back, stripes
                Part(go, PrimitiveType.Cube, new Vector3(0f, 1.05f, mid - 0.55f), new Vector3(wid - 0.35f, 0.42f, len * 0.36f), glass);
                Part(go, PrimitiveType.Cube, new Vector3(0f, 0.9f, s.frontAxle - 0.4f), new Vector3(0.6f, 0.12f, 0.9f), trim);
                Part(go, PrimitiveType.Cube, new Vector3(0f, 0.86f, mid), new Vector3(0.35f, 0.02f, len - 0.05f), Color.white);
                break;
        }
        Part(go, PrimitiveType.Cube, new Vector3(0f, 0.6f, mid + len * 0.5f + 0.01f), new Vector3(wid - 0.4f, 0.12f, 0.02f), new Color(1f, 1f, 0.85f));

        for (int i = 0; i < 4; i++)
        {
            var pivot = new GameObject("Wheel" + i).transform;
            pivot.SetParent(go.transform, false);
            pivot.localPosition = car.anchors[i];
            float d = s.wheelRadius * 2f;
            var tyre = Part(pivot.gameObject, PrimitiveType.Cylinder, Vector3.zero, new Vector3(d, 0.13f, d), new Color(0.08f, 0.08f, 0.08f));
            tyre.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            car.wheelVisuals[i] = pivot;
        }

        AddBlob(go, wid, len);
        return car;
    }

    void AddBlob(GameObject go, float wid, float len)
    {
        var blob = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        blob.name = "BlobShadow";
        DestroyImmediate(blob.GetComponent<Collider>());
        blob.transform.SetParent(go.transform, false); // destroyed with the car
        blob.transform.localScale = new Vector3(wid + 0.3f, 0.005f, len + 0.3f);
        var br = blob.GetComponent<Renderer>();
        br.sharedMaterial = Mat(new Color(0.08f, 0.08f, 0.08f));
        br.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        blob.AddComponent<BlobShadow>().car = go.transform;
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

    void RoadStrip(List<Vector3> pts, float width, Color? color, PhysicsMaterial surface)
    {
        for (int i = 0; i < pts.Count - 1; i++)
        {
            Vector3 a = pts[i], b = pts[i + 1];
            Asphalt("Road", (a + b) * 0.5f, new Vector3(width, 0f, Vector3.Distance(a, b) + 2f), Quaternion.LookRotation(b - a), color, surface);
        }
    }

    void Asphalt(string name, Vector3 center, Vector3 size, Quaternion rot, Color? color = null, PhysicsMaterial surface = null)
    {
        // Top surface sits 2 cm above the ground so wheels roll on it cleanly.
        var o = Box(name, center + Vector3.up * -0.08f, new Vector3(size.x, 0.2f, size.z), color ?? new Color(0.18f, 0.18f, 0.2f));
        o.transform.rotation = rot;
        o.GetComponent<Collider>().sharedMaterial = surface ?? Surfaces.Asphalt;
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
