using System.Collections.Generic;
using UnityEngine;

// Boots the game: sky, light, the map (Level + TileStreamer), race events, car, camera, tiers and HUD.
public class World : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (FindAnyObjectByType<World>() == null) new GameObject("ApexCoast").AddComponent<World>();
    }

    static Color Sky => Level.Sky;
    public static Vector3 SpawnPos => Level.SpawnPos;

    Material baseMat;
    readonly Dictionary<Color, Material> mats = new();
    Transform staticRoot;
    public TileStreamer Streamer { get; private set; }
    public DayNight DayNight { get; private set; }
    public Weather Weather { get; private set; }
    public Traffic Traffic { get; private set; }
    public SkillEvents Events { get; private set; }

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

        // Always-loaded map: land, sea, streets, highway, bridge, trail, HQ, drift pad
        Level.BuildStatic(staticRoot, Mat);
        RenderSettings.skybox = new Material(Resources.Load<Material>("SkyMat"));
        RenderSettings.defaultReflectionMode = UnityEngine.Rendering.DefaultReflectionMode.Custom;
        RenderSettings.customReflectionTexture = Resources.Load<Cubemap>("SkyCube");
        RenderSettings.skybox.SetTexture("_SkyPhoto", RenderSettings.customReflectionTexture);

        // Sprint along Coral Highway: gates every ~10 samples, finish near the end
        var race = new GameObject("Race").AddComponent<RaceManager>();
        List<Vector3> path = Level.HighwayPath;
        var gateIdx = new List<int>();
        for (int i = 2; i < path.Count - 3; i += 12) gateIdx.Add(i);
        gateIdx.Add(path.Count - 2);
        race.path = path;
        race.checkpoints = new Checkpoint[gateIdx.Count]; race.gateAt = gateIdx;
        race.gateRenderers = new Renderer[gateIdx.Count][];
        for (int g = 0; g < gateIdx.Count; g++)
        {
            int i = gateIdx[g];
            Vector3 dir = path[i + 1] - path[i];
            race.checkpoints[g] = Gate(g, path[i], Quaternion.LookRotation(new Vector3(dir.x, 0f, dir.z)), race, out race.gateRenderers[g]);
        }

        var zone = new GameObject("DriftZoneTrigger");
        zone.transform.position = Level.DriftArea.center + Vector3.up * 3f;
        var zc = zone.AddComponent<BoxCollider>();
        zc.isTrigger = true;
        zc.size = new Vector3(Level.DriftArea.size.x - 2f, 6f, Level.DriftArea.size.z - 2f);
        zone.AddComponent<DriftZone>().race = race;

        Events = race.gameObject.AddComponent<SkillEvents>();
        Events.race = race;

        // Camera, car, streamed scenery, quality tiers, HUD
        I = this;
        this.race = race;
        specs = Resources.LoadAll<CarSpec>("Cars");
        System.Array.Sort(specs, (a, b) => string.CompareOrdinal(a.name, b.name));

        var camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
        camGo.tag = "MainCamera";
        var cam = camGo.GetComponent<Camera>();
        cam.clearFlags = CameraClearFlags.Skybox;
        cam.backgroundColor = Sky;
        cam.nearClipPlane = 0.3f;
        chase = camGo.AddComponent<ChaseCamera>();
        SpawnCar(GameSettings.Car);

        Streamer = new GameObject("Tiles").AddComponent<TileStreamer>();
        Streamer.mat = Mat;
        var glow = new Material(Resources.Load<Material>("GlowMat"));
        glow.EnableKeyword("_EMISSION");
        Streamer.glow = glow;
        Landmarks.Build(staticRoot, Mat, glow);
        var life = new GameObject("Coastal life").AddComponent<CoastLife>();
        life.Init(cam.transform, Mat(new Color(0.77f,0.78f,0.79f)), Mat(new Color(0.75f,0.86f,0.88f)));
        Streamer.Init();
        Places.Build(staticRoot, Mat, glow, Streamer.Facades);
        Streamer.target = Car.transform;
        CarChanged += c => Streamer.target = c.transform;

        var tiers = gameObject.AddComponent<TierManager>();
        tiers.cam = cam;
        tiers.sun = sun;
        DayNight = gameObject.AddComponent<DayNight>();
        DayNight.sun = sun; DayNight.water = new Material(Resources.Load<Material>("WaterMat")); GameObject.Find("Sea").GetComponent<Renderer>().sharedMaterial = DayNight.water; DayNight.cam = cam; DayNight.glow = glow; DayNight.facades = Streamer.Facades;
        AddHeadlight(Car);
        CarChanged += AddHeadlight;
        Weather = gameObject.AddComponent<Weather>();
        Weather.cam = cam; Weather.dayNight = DayNight; Weather.rainMat = Resources.Load<Material>("RainMat");

        // Colour grading + bloom (only drawn on Mid/High: the camera's post-processing switch is per tier)
        var vol = new GameObject("Post").AddComponent<UnityEngine.Rendering.Volume>();
        vol.isGlobal = true;
        vol.sharedProfile = Resources.Load<UnityEngine.Rendering.VolumeProfile>("PostProfile");

        DayNight.BindProfile(vol.profile); // instance only, preserve the source asset

        Traffic = new GameObject("Traffic").AddComponent<Traffic>();
        Traffic.player = Car.transform;
        CarChanged += c => Traffic.player = c.transform;

        tiers.Changed = t =>
        {
            Traffic.SetCount(t switch { Tier.Lite => 3, Tier.Low => 5, Tier.Mid => 8, _ => 12 });
            Streamer.Configure(t >= Tier.High ? 3 : t == Tier.Mid ? 2 : 1, TierManager.DecorShare[(int)t]);
            life.SetTier(t);
            Weather.SetBudget(t);
            DayNight.headlights = t > Tier.Lite; DayNight.farBeams = t >= Tier.High;
            Weather.SetFogBase(tiers.FogStart, tiers.FogEnd);
        };
        tiers.Init();

        var ui = gameObject.AddComponent<GameUI>();
        ui.race = race; ui.tiers = tiers;
        ui.Build();

        Debug.Log($"[ApexCoast] Ready {Application.version}, {SystemInfo.graphicsDeviceType}, {tiers.Current}, {Level.Roads.Length} roads, {specs.Length} cars");
        AutoTest.StartIfRequested(gameObject);
    }

    // ---- cars ----

    public static World I { get; private set; }
    public CarSpec[] specs;
    public CarController Car { get; private set; }
    public System.Action<CarController> CarChanged;
    RaceManager race;
    public RaceManager Race => race;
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
            pos = Car.transform.position;
            var heading = Vector3.ProjectOnPlane(Car.transform.forward, Vector3.up);
            rot = heading.sqrMagnitude > 0.001f ? Quaternion.LookRotation(heading) : Car.respawnRot;
            rPos = Car.respawnPos; rRot = Car.respawnRot;
            Destroy(Car.gameObject);
        }
        var selected = Garage.Tuned(specs[index]);
        // The lobby pauses before the first physics tick. Seat the tyres on the
        // actual deck instead of displaying the default spawn clearance.
        if ((!Car || Time.timeScale == 0f) && Physics.Raycast(pos + Vector3.up, Vector3.down,
            out var surface, 2.5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            && surface.normal.y > 0.985f && !surface.rigidbody)
            pos.y = surface.point.y + selected.restLength - 0.08f + selected.wheelRadius - 0.3f;
        Car = BuildCar(selected, pos, rot);
        Garage.ApplyPaint(Car.gameObject, specs[index]);
        Car.gameObject.AddComponent<CarAudio>().car = Car;
        Car.SetRespawn(rPos, rRot);
        Car.assists = GameSettings.Assists;
        race.SetPlayer(Car);
        chase.car = Car;
        CarChanged?.Invoke(Car);
        Resources.UnloadUnusedAssets(); // frees the previous car's model
    }

    void AddHeadlight(CarController c)
    {
        var l = new GameObject("Headlight").AddComponent<Light>();
        l.transform.SetParent(c.transform, false);
        l.transform.localPosition = new Vector3(0f, 0.9f, c.spec.frontAxle + 0.9f);
        l.transform.localRotation = Quaternion.Euler(6f, 0f, 0f);
        l.type = LightType.Spot;
        l.range = 60f; l.spotAngle = 75f; l.innerSpotAngle = 30f;
        l.color = new Color(1f, 0.95f, 0.85f);
        l.shadows = LightShadows.None;
        l.enabled = false;
        DayNight.headlight = l;

        // The near beam meets the road too flat to reach past 15 m
        var f = Instantiate(l, c.transform);
        f.transform.localPosition += Vector3.up * 1.1f;
        f.transform.localRotation = Quaternion.Euler(2f, 0f, 0f);
        f.range = 120f; f.spotAngle = 28f; f.innerSpotAngle = 3f;
        DayNight.farBeam = f;
    }

    public CarController SpawnRival(CarSpec s, Vector3 pos, Quaternion rot)
    {
        var c = BuildCar(s, pos, rot);
        c.assists = true;
        c.SetRespawn(pos, rot);
        return c;
    }

    CarController BuildCar(CarSpec s, Vector3 pos, Quaternion rot)
    {
        float began = Time.realtimeSinceStartup;
        var go = new GameObject(s.displayName);
        go.layer = 2; // Ignore Raycast, so the wheel rays never hit the car itself
        go.transform.SetPositionAndRotation(pos, rot);
        go.AddComponent<Rigidbody>();
        var car = go.AddComponent<CarController>();
        car.Init(s);
        go.AddComponent<CarFx>().car = car;

        float len0 = s.frontAxle - s.rearAxle + 1.4f, wid0 = s.halfTrack * 2f + 0.2f, mid0 = (s.frontAxle + s.rearAxle) * 0.5f;
        var model = s.Model; float loaded = Time.realtimeSinceStartup;
        if (model)
        {
            // Real model: its origin is on the ground at mid-wheelbase, so drop it by the resting ride height.
            var m = Instantiate(model, go.transform, false);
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
            if (Time.realtimeSinceStartup - began > 0.016f) Debug.Log($"[car] {s.displayName}: loading {(loaded - began) * 1000f:0} ms, the rest {(Time.realtimeSinceStartup - loaded) * 1000f:0} ms");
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

    static void DropCollider(GameObject o)
    {
        var c = o.GetComponent<Collider>();
        if (!c) return; // A stripped primitive may have no physics component.
        c.enabled = false;
        Destroy(c);
    }

    Mesh shadowDisc;
    void AddBlob(GameObject go, float wid, float len)
    {
        // A visual shadow needs no collider. Android can strip the implicit
        // CapsuleCollider created by CreatePrimitive(Cylinder).
        if (!shadowDisc)
        {
            const int sides = 24;
            var vertices = new Vector3[sides + 1];
            var triangles = new int[sides * 3];
            for (int k = 0; k < sides; k++)
            {
                float a = k * 2f * Mathf.PI / sides;
                vertices[k+1] = new Vector3(Mathf.Sin(a),0f,Mathf.Cos(a)) * 0.5f;
                triangles[k*3+1] = k+1;
                triangles[k*3+2] = (k+1)%sides + 1;
            }
            shadowDisc = new Mesh { name = "Contact shadow disc", vertices = vertices, triangles = triangles };
            shadowDisc.RecalculateNormals();
            shadowDisc.UploadMeshData(true);
        }
        var blob = new GameObject("BlobShadow");
        blob.AddComponent<MeshFilter>().sharedMesh = shadowDisc;
        blob.transform.SetParent(go.transform, false); // destroyed with the car
        blob.transform.localScale = new Vector3(wid + 0.3f, 0.005f, len + 0.3f);
        var br = blob.AddComponent<MeshRenderer>();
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
        trig.size = new Vector3(34f, 10f, 2f); // wider than the road: running wide in a bend still counts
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

    // ---- helpers ----

    GameObject Part(GameObject parent, PrimitiveType type, Vector3 localPos, Vector3 scale, Color c)
    {
        var o = GameObject.CreatePrimitive(type);
        DropCollider(o);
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
