using System.Collections;
using System.IO;
using System.Text;
using UnityEngine;

// Hands-free test drive, only when the game is started with "-autotest <outputFolder>".
// For each car: launch, corner, handbrake drift, then screenshots + a report, then quits.
public class AutoTest : MonoBehaviour
{
    string outDir;
    readonly StringBuilder log = new();

    public static void StartIfRequested(GameObject host)
    {
        string[] args = System.Environment.GetCommandLineArgs();
        int i = System.Array.IndexOf(args, "-autotest");
        if (i < 0 || i + 1 >= args.Length) return;
        host.AddComponent<AutoTest>().outDir = args[i + 1];
    }

    IEnumerator Start()
    {
        Directory.CreateDirectory(outDir);
        Application.runInBackground = true; // using the laptop for something else must not pause the test
        gameObject.AddComponent<FrameProbe>();
        RaceManager.SaveRecords = false;
        if (Application.isBatchMode) AudioListener.volume = 0f; // hidden run: somebody may be using the laptop
        TierManager.Pinned = true; // test load must not lower the player's saved quality
        { var a0 = System.Environment.GetCommandLineArgs();
          if (System.Array.IndexOf(a0, "-nodaynight") >= 0) World.I.DayNight.enabled = false;
          if (System.Array.IndexOf(a0, "-noweather") >= 0) World.I.Weather.enabled = false;
          if (System.Array.IndexOf(a0, "-nopost") >= 0) FindAnyObjectByType<UnityEngine.Rendering.Volume>().enabled = false; }
        var w = World.I;
        var oldScheme = GameSettings.Scheme; int oldCar = GameSettings.Car; // restored at the end
        GameSettings.Scheme = ControlScheme.Pro; // so the test controls gas itself
        // Private flat test pad far from the level, so results don't depend on hitting buildings.
        var pad = GameObject.CreatePrimitive(PrimitiveType.Cube);
        pad.transform.position = new Vector3(9000f, -0.48f, 2000f);
        pad.transform.localScale = new Vector3(800f, 1f, 800f);
        pad.GetComponent<Collider>().sharedMaterial = Surfaces.Asphalt;
        pad.GetComponent<Renderer>().sharedMaterial = Resources.Load<Material>("ConcreteMat"); // the built-in default shows pink in URP
        Vector3 testSpawn = new(9000f, 0.6f, 1650f);
        var ui = FindAnyObjectByType<GameUI>();
        ui.enabled = false; // test drives the car instead of touch / keyboard

        var args = System.Environment.GetCommandLineArgs();
        CheckRoads();
        yield return Resources.UnloadUnusedAssets(); if (!Shader.GetGlobalTexture("_ApexNoise")) Log("Sky, road and wind texture was thrown away  FAILED");
        if (System.Array.IndexOf(args, "-fastdrive") >= 0) { Time.timeScale = 3f; goto race; }
        if (System.Array.IndexOf(args, "-views") >= 0) { yield return Views(); goto end; }
        if (System.Array.IndexOf(args, "-costs") >= 0) { yield return Costs(); goto end; }
        if (System.Array.IndexOf(args, "-brakes") >= 0) { yield return Brakes(pad, testSpawn); goto end; }
        if (System.Array.IndexOf(args, "-raceonly") >= 0) goto race; // quick run: only the AI race
        int carCount = System.Array.IndexOf(args, "-allcars") >= 0 ? w.specs.Length : 3;
        for (int c = 0; c < carCount; c++)
        {
            w.SpawnCar(c);
            CarController car = w.Car;
            car.SetRespawn(testSpawn, Quaternion.identity);
            car.Respawn();
            yield return new WaitForSeconds(1f);
            Log($"== {car.spec.displayName} ({car.spec.carClass}) wheelsGrounded={car.WheelsGrounded} y={car.transform.position.y:0.00}");

            // Launch: time to 100 km/h, speed after 8 s
            float t0 = Time.time, t100 = -1f;
            while (Time.time - t0 < 6f)
            {
                Drive(car, 0f, 1f, false);
                if (t100 < 0f && car.SpeedKmh >= 100f) t100 = Time.time - t0;
                yield return null;
            }
            Log($"0-100 km/h: {(t100 < 0 ? "not reached" : t100.ToString("0.0") + " s")}, speed after 6 s: {car.SpeedKmh:0} km/h");
            ScreenCapture.CaptureScreenshot(Path.Combine(outDir, $"{c}_{car.spec.name}_launch.png"));

            // Steady corner: max drift angle, roll-overs
            yield return Phase(car, 2f, 0.6f, 1f, false, "corner (full gas)");
            // Handbrake drift
            yield return Phase(car, 1f, 0.5f, 1f, true, "handbrake flick");
            yield return Phase(car, 2f, -0.2f, 1f, false, "hold drift");
            yield return Phase(car, 1f, 0f, 0f, false, "recover");
        }

        // Same car, same pad, every surface: full gas for 4 s, then a hard corner. Worse ground must mean slower and wider.
        w.SpawnCar(1);
        foreach (var (name, m, kind) in new[] { ("tarmac", Surfaces.Asphalt, Weather.Kind.Clear), ("wet tarmac", Surfaces.Asphalt, Weather.Kind.Rain), ("gravel", Surfaces.Dirt, Weather.Kind.Clear), ("grass", Surfaces.Grass, Weather.Kind.Clear), ("wet grass", Surfaces.Grass, Weather.Kind.Rain), ("sand", Surfaces.Sand, Weather.Kind.Clear) })
        {
            pad.GetComponent<Collider>().sharedMaterial = m; w.Weather.Force(kind, true); w.Car.SetRespawn(testSpawn, Quaternion.identity); w.Car.Respawn(); yield return new WaitForSeconds(1f);
            for (float t = 0f; t < 4f; t += Time.deltaTime) { Drive(w.Car, 0f, 1f, false); yield return null; }
            float v = w.Car.SpeedKmh, lean = 0f, up = 1f, yaw0 = w.Car.transform.eulerAngles.y; Vector3 at0 = w.Car.Velocity.normalized;
            ScreenCapture.CaptureScreenshot(Path.Combine(outDir, $"s_{name.Replace(' ', '_')}.png"));
            for (float t = 0f; t < 1.5f; t += Time.deltaTime) { Drive(w.Car, 1f, 0.3f, false); up = Mathf.Min(up, w.Car.transform.up.y); lean = Mathf.Max(lean, Mathf.Abs(Mathf.Asin(w.Car.transform.right.y)) * Mathf.Rad2Deg); yield return null; }
            Log($"surface {name}: {v:0} km/h after 4 s, turned {Vector3.Angle(at0, w.Car.Velocity):0} deg in 1.5 s, lean {lean:0.0} deg, min upright {up:0.00}");
        }
        pad.GetComponent<Collider>().sharedMaterial = Surfaces.Asphalt; w.Weather.Force(Weather.Kind.Clear, true);

        // World tour per tier: jump the car along the highway and through the city, measure FPS, worst frame
        // (tile streaming hitches) and how many tiles are loaded. Screenshots at a few landmarks.
        var tiers = FindAnyObjectByType<TierManager>();
        var path = Level.HighwayPath;
        var stops = new System.Collections.Generic.List<(Vector3 pos, Vector3 dir, string shot)>
        {
            (Level.SpawnPos, Vector3.forward, "spawn"),
            (new Vector3(500f, 0.6f, 410f), Vector3.forward, "downtown"),
            (new Vector3(200f, 0.6f, -140f), Vector3.forward, "driftzone"),
            (Level.Roads[^1].coarse[10] + Vector3.up * 0.6f, Level.Roads[^1].coarse[11] - Level.Roads[^1].coarse[10], "trail"),
            (new Vector3(200f, 0.6f, 900f), Vector3.right, null),
        };
        foreach (var r in Level.Roads) // every highway, a stop about every 400 m
            for (int k = 6; k < r.coarse.Count - 1; k += 22)
                stops.Add((r.coarse[k] + Vector3.up * 0.6f, new Vector3(r.coarse[k + 1].x - r.coarse[k].x, 0f, r.coarse[k + 1].z - r.coarse[k].z), null));
        foreach (Tier tier in new[] { Tier.Ultra, Tier.High, Tier.Mid, Tier.Low, Tier.Lite })
        {
            tiers.SetManual(tier);
            yield return new WaitForSeconds(1f);
            var durations = new System.Collections.Generic.List<float>(8192);
            long maxAllocated = 0;
            int frames = 0; float time = 0f, worst = 0f; int maxTiles = 0;
            foreach (var (pos, dir, shot) in stops)
            {
                w.Car.SetRespawn(pos - Vector3.up * 0.8f, Quaternion.LookRotation(dir));
                w.Car.Respawn();
                float t0 = Time.unscaledTime;
                while (Time.unscaledTime - t0 < 1.2f)
                {
                    Drive(w.Car, 0f, 0.5f, false);
                    yield return null;
                    durations.Add(Time.unscaledDeltaTime);
                    frames++; time += Time.unscaledDeltaTime; worst = Mathf.Max(worst, Time.unscaledDeltaTime);
                    if (Time.unscaledDeltaTime > 0.1f) Log($"  slow frame {Time.unscaledDeltaTime * 1000f:0} ms at {pos} ({Time.unscaledTime - t0:0.0} s after teleport), tiles {w.Streamer.LoadedCount}");
                    maxTiles = Mathf.Max(maxTiles, w.Streamer.LoadedCount);
                }
                maxAllocated = System.Math.Max(maxAllocated, UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong());
                if (shot != null) { ScreenCapture.CaptureScreenshot(Path.Combine(outDir, $"{tier}_{shot}.png")); yield return null; yield return null; } // keep PNG saving out of the timing
            }
            if (durations.Count > 0)
            {
                durations.Sort();
                float p95 = durations[Mathf.CeilToInt(durations.Count * 0.95f) - 1] * 1000f;
                Log($"{tier} timing: p95 {p95:0.0} ms, highest sampled Unity allocation {maxAllocated / 1048576f:0.0} MiB");
            }
            Log($"{tier} tour: {stops.Count} stops, avg {frames / time:0} FPS, worst frame {worst * 1000f:0} ms, max tiles {maxTiles}, traffic {w.Traffic.Count}");
        }
        // Looks: night, rain, fog in downtown on High
        tiers.SetManual(Tier.Ultra);
        w.Car.SetRespawn(new Vector3(500f, 0f, 380f), Quaternion.identity);
        w.Car.Respawn();
        foreach (var (name, time, kind) in new[] { ("noon", 0.5f, Weather.Kind.Clear), ("sunset", 0.73f, Weather.Kind.Clear), ("night", 0.02f, Weather.Kind.Clear), ("rain", 0.55f, Weather.Kind.Rain), ("fog", 0.4f, Weather.Kind.Fog) })
        {
            w.DayNight.time = time;
            w.Weather.Force(kind, true);
            float t0 = Time.unscaledTime;
            while (Time.unscaledTime - t0 < 1.5f) { Drive(w.Car, 0f, 0.3f, false); yield return null; }
            ScreenCapture.CaptureScreenshot(Path.Combine(outDir, $"look_{name}.png"));
            yield return null;
        }
        w.Weather.Force(Weather.Kind.Clear, true);
        tiers.SetManual(null);
        yield return null;

    race:
        // Garage: tuning math, and a look at both menu screens
        {
            var s = w.specs[1]; float force = s.driveForce; int credits = Garage.Credits;
            var t = Garage.Tune(s, 3, 3, 3);
            Garage.Earn(500);
            bool ok = t.driveForce > force * 1.2f && t.rearGrip > s.rearGrip && t.nitroBoost > s.nitroBoost && t.name == s.name && s.driveForce == force && Garage.Credits == credits;
            int painted = Garage.Repaint(w.Car.gameObject, new Color(0.05f, 0.55f, 0.6f));
            Log($"Garage: {(ok && painted > 0 ? "ok" : "FAILED")}, paint slots {painted}");
            yield return new WaitForSeconds(6f); // let the splash screen fade
            ui.ShowMenu(true); yield return null; yield return null;
            ScreenCapture.CaptureScreenshot(Path.Combine(outDir, "menu.png")); yield return null; yield return null;
            ui.ShowGarage(true); yield return null; yield return null;
            ScreenCapture.CaptureScreenshot(Path.Combine(outDir, "garage.png")); yield return null; yield return null;
            ui.ShowMenu(false);
        }

        if (System.Array.IndexOf(args, "-fastdrive") >= 0) Time.timeScale = 3f;
        // Skill events: hit the ramp, then the speed trap, at 35 m/s
        {
            Vector3 trap = Level.HighwayPath[Level.TrapIndex - 3], to = Level.HighwayPath[Level.TrapIndex] - trap;
            foreach (var (name, pos, dir) in new[] { ("jump", Level.RampBase - Vector3.right * 60f, Vector3.right), ("trap", trap, to.normalized) })
            {
                w.Car.SetRespawn(pos, Quaternion.LookRotation(dir));
                w.Car.Respawn();
                yield return new WaitForSeconds(0.7f);
                w.Car.GetComponent<Rigidbody>().linearVelocity = dir * 35f;
                float t0 = Time.time; bool shot = false;
                while (Time.time - t0 < 5f)
                {
                    Drive(w.Car, 0f, 1f, false);
                    if (!shot && (name == "jump" ? w.Car.transform.position.x > Level.RampBase.x + 22f : w.Events.LastTrap > 0f)) { shot = true; ScreenCapture.CaptureScreenshot(Path.Combine(outDir, name + ".png")); }
                    yield return null;
                }
            }
            Log($"Events: jump {w.Events.LastJump:0} m, speed trap {w.Events.LastTrap:0} km/h{(w.Events.LastJump < 8f || w.Events.LastTrap < 60f ? "  FAILED" : "")}, upright {w.Car.transform.up.y:0.00}");
        }

        // Trees: a car driven into a trunk must stop there
        {
            var contact = w.Car.gameObject.AddComponent<TreeContactProbe>();
            Vector3 tree = TreeField.AnyTrunk(); tree.y = Island.GroundY(tree);
            w.Car.SetRespawn(tree - Vector3.forward * 9f + Vector3.up * (Island.GroundY(tree - Vector3.forward * 9f) - tree.y), Quaternion.identity); w.Car.Respawn();
            float far = -9f; for (float t0 = Time.time; Time.time - t0 < 4f;) { Drive(w.Car, 0f, 1f, false); far = Mathf.Max(far, w.Car.transform.position.z - tree.z); yield return null; }
            // A post-impact ray can miss a thin trunk when a car glances off it.
            Log($"Tree trunk: closest {-far:0.0} m before centre, collision {contact.Hit}, up {w.Car.transform.up.y:0.00}{(!contact.Hit || far > -1f || far < -3.5f ? "  FAILED" : "")}");
            Destroy(contact);
        }

        // AI race: the player car is driven by the same AI through the sprint against 3 rivals
        {
            var race = w.Race; var p = race.path;
            Vector3 d0 = p[1] - p[0];
            w.Car.SetRespawn(p[0], Quaternion.LookRotation(new Vector3(d0.x, 0f, d0.z)));
            w.Car.Respawn();
            yield return new WaitForSeconds(0.5f);
            var me = w.Car.gameObject.AddComponent<AIDriver>();
            me.car = w.Car; me.path = p;
            int mine0 = w.Car.Respawns;
            float t0 = Time.time; bool shot = false;
            float widest = 0f; int wideAt = 0;
            while (Time.time - t0 < 300f && race.LastPlace == 0)
            {
                { int i = Mathf.Clamp(me.Index, 1, p.Count - 2); Vector3 side = Vector3.Cross(Vector3.up, (p[i + 1] - p[i - 1]).normalized); float off = Mathf.Abs(Vector3.Dot(w.Car.transform.position - p[i], side)); if (off > widest) { widest = off; wideAt = i; } }
                if (!shot && Time.time - t0 > 25f) { shot = true; ScreenCapture.CaptureScreenshot(Path.Combine(outDir, "race.png")); }
                yield return null;
            }
            var buf = new float[1024]; float peak = 0f;
            float first = -1f;
            for (int f = 0; f < 30; f++)
            {
                AudioListener.GetOutputData(buf, 0);
                foreach (float s in buf) peak = Mathf.Max(peak, Mathf.Abs(s));
                if (f == 0) first = peak;
                yield return null;
            }
            var clipData = new float[2000]; float clipPeak = 0f;
            w.Car.GetComponent<AudioSource>().clip.GetData(clipData, 0);
            foreach (float s in clipData) clipPeak = Mathf.Max(clipPeak, Mathf.Abs(s));
            var src = w.Car.GetComponent<AudioSource>();
            Log($"Sound: peak {peak:0.00}{(Application.isBatchMode ? " (muted)" : peak < 0.01f || peak > 0.99f ? "  FAILED" : "")} (first read {first:0.00}, clip {clipPeak:0.00}, listener volume {AudioListener.volume:0.0}, focused {Application.isFocused}, playing {src.isPlaying}, volume {src.volume:0.00}, sample {src.timeSamples}, dsp {AudioSettings.dspTime:0.0} s of {Time.realtimeSinceStartup:0.0})");
            Log($"AI race: widest {widest:0.0} m from the road's middle, at path index {wideAt}");
            int mine = w.Car.Respawns - mine0, theirs = 0; foreach (var a in FindObjectsByType<AIDriver>()) if (a.rival) theirs += a.car.Respawns; // racers only, not traffic
            Log(race.LastPlace == 0 ? $"AI race: did not finish in 300 s (path index {me.Index}/{p.Count}, {race.Status.Replace("\n", " ")})"
                : $"AI race: finished {race.LastPlace} of {RaceManager.Rivals + 1} in {race.LastTime:0.0} s; player respawns {mine}, rival respawns {theirs}");
            Destroy(me);
        }

    end:
        GameSettings.Scheme = oldScheme; GameSettings.Car = oldCar;
        done = true;
        yield return new WaitForSeconds(1f);
        Application.Quit();
    }

    // So nobody watching takes the test for the game; left out of the picture runs
    void OnGUI()
    {
        if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-views") < 0) GUI.Box(new Rect(Screen.width / 2 - 170, 8, 340, 24), "AUTOMATIC TEST - closes by itself");
    }

    // Postcards: fixed camera spots around the island, car parked in view where it makes sense, HUD hidden.
    IEnumerator Views()
    {
        var w = World.I; var tiers = FindAnyObjectByType<TierManager>(); var args = System.Environment.GetCommandLineArgs(); int ti = System.Array.IndexOf(args, "-tier"); tiers.SetManual(ti > 0 ? System.Enum.Parse<Tier>(args[ti + 1]) : Tier.Ultra); // -tier Lite
        var cam = Camera.main; cam.GetComponent<ChaseCamera>().enabled = false;
        foreach (var c in FindObjectsByType<Canvas>()) c.enabled = false;
        w.DayNight.dayLengthSec = 1e9f;
        Vector3 Pt(Road r, float at) => r.path[Mathf.Clamp((int)(at * r.path.Count), 2, r.path.Count - 8)];
        // Beside the car on a named road, looking along it: at = 0..1 along the road
        (string, Vector3, Vector3, Road, float, float) Drive(string name, string road, float at, float time, float side = 4f, float up = 2.1f, float back = 8.5f, bool turn = false)
        {
            var r = Level.Named(road); if (r == null) return default; int i = Mathf.Clamp((int)(at * r.path.Count), 8, r.path.Count - 12); Vector3 d = (r.path[i + 1] - r.path[i]).normalized * (turn ? -1f : 1f);
            return (name, r.path[i] - d * back + Vector3.Cross(Vector3.up, d) * side + Vector3.up * up, r.path[i] + d * 7f + Vector3.up * 1.2f, r, turn ? -at : at, time);
        }
        (string, Vector3, Vector3, Road, float, float) Air(string name, Vector3 from, Vector3 to, float time) => (name, from, to, null, 0f, time);
        var shots = new (string name, Vector3 cam, Vector3 look, Road road, float at, float time)[]
        {
            Air("country", new(600f, 1500f, -1500f), new(-200f, 0f, 2200f), 0.45f),
            Air("auckland", new(1500f, 120f, -620f), new(500f, 20f, 400f), 0.42f), Air("rotorua", new(-380f, 120f, 900f), new(-800f, 30f, 450f), 0.4f), Air("taupo", new(-620f, 130f, 880f), new(-800f, 60f, 2500f), 0.42f),
            Air("tongariro", new(-250f, 190f, 2250f), new(-820f, 150f, 2650f), 0.36f), Air("taranaki", new(900f, 90f, 1600f), new(330f, 130f, 2150f), 0.6f), Air("wellington", new(-620f, 90f, 3100f), new(-1000f, 10f, 3450f), 0.42f),
            Air("strait", new(-300f, 130f, 3350f), new(-800f, 0f, 3700f), 0.45f), Air("aoraki", new(-230f, 150f, 6150f), new(260f, 190f, 5500f), 0.4f), Air("pukaki", new(-420f, 110f, 6750f), new(150f, 190f, 5550f), 0.44f),
            Air("queenstown", new(330f, 130f, 7350f), new(40f, 50f, 7100f), 0.42f), Air("milford", new(1330f, 60f, 6480f), new(1120f, 90f, 6700f), 0.4f), Air("milfordhigh", new(1750f, 260f, 6250f), new(1100f, 40f, 6700f), 0.44f),
            Drive("d_thermal", "Thermal Explorer Highway", 0.28f, 0.4f), Drive("d_taupo", "Thermal Explorer Highway", 0.8f, 0.42f, -4f), Drive("d_desert", "Desert Road", 0.3f, 0.36f), Drive("d_surf", "Surf Highway", 0.5f, 0.6f), Drive("d_north", "Twin Coast Highway", 0.6f, 0.42f),
            Drive("d_strait", "Alpine Pacific Highway", 0.12f, 0.45f, 5f, 3f), Drive("d_plains", "Alpine Pacific Highway", 0.8f, 0.4f), Drive("d_inland", "Inland Scenic Route", 0.45f, 0.42f), Drive("d_queens", "Inland Scenic Route", 0.95f, 0.4f, -4f), Drive("d_cook", "Mount Cook Road", 0.5f, 0.38f),
            Drive("d_milford", "Milford Road", 0.85f, 0.42f), Drive("d_glacier", "Glacier Highway", 0.5f, 0.44f), Drive("d_sunset", "Glacier Highway", 0.35f, 0.735f, -5f, 2.6f),
            Drive("r_road", "Desert Road", 0.3f, 0.45f), Drive("r_milford", "Milford Road", 0.85f, 0.42f), Air("r_city", new(508f, 2.4f, 330f), new(500f, 8f, 500f), 0.42f), Drive("n_grass", "Alpine Pacific Highway", 0.8f, 0.4f, 11f, 0.9f, 3f), Drive("n_road", "Surf Highway", 0.5f, 0.4f, 1.5f, 0.7f, 5f), Air("n_beach", new(890f, -10f, 100f), new(1020f, 0f, -30f), 0.4f),
            Air("city", new(508f, 2.4f, 330f), new(500f, 14f, 500f), 0.42f), Air("citynight", new(506f, 3f, 130f), new(500f, 22f, 330f), 0.95f), Air("harbour", new(420f, 35f, -330f), new(560f, 15f, 200f), 0.45f), Drive("night", Level.Roads[0].name, 0.3f, 0.95f, 0f, 2.6f, 9f), Air("wheel", new(190f, 5f, -120f), new(80f, 32f, -70f), 0.72f),
        };
        foreach (var (name, pos, look, road, at, time) in shots)
        {
            if (name == null) continue; // that road is not on this map
            w.DayNight.time = time; w.Weather.Force(name.StartsWith("r_") ? Weather.Kind.Rain : Weather.Kind.Clear, true);
            var r = road ?? Level.Roads[0]; Vector3 spot = road != null ? Pt(r, Mathf.Abs(at)) : new Vector3(pos.x, 0f, pos.z) - (look - pos).normalized * 15f;
            Vector3 fwd = road != null ? (look - spot) : look - pos; fwd.y = 0f;
            w.Car.SetRespawn(spot, Quaternion.LookRotation(fwd)); w.Car.Respawn();
            Vector3 cp = pos; cp.y = Mathf.Max(cp.y, Island.GroundY(cp) + 1.8f);
            w.Car.GetComponent<Rigidbody>().isKinematic = road == null;
            for (float t = 0f; t < 3f; t += Time.unscaledDeltaTime) { AutoTest.Drive(w.Car, 0f, 0f, false); cam.transform.position = cp; cam.transform.LookAt(look); yield return null; }
            ScreenCapture.CaptureScreenshot(Path.Combine(outDir, $"v_{name}.png")); yield return null; yield return null;
            Log($"{name}: {tiers.Fps:0} FPS");
            w.Car.GetComponent<Rigidbody>().isKinematic = false;
        }
        tiers.SetManual(null);
    }

    // What each Ultra feature costs: average frame time with everything on, then with one thing off at a time.
    IEnumerator Costs()
    {
        var w = World.I; var tiers = FindAnyObjectByType<TierManager>(); var cam = Camera.main; cam.GetComponent<ChaseCamera>().enabled = false;
        var args = System.Environment.GetCommandLineArgs(); int ti = System.Array.IndexOf(args, "-tier"); var tier = ti > 0 ? System.Enum.Parse<Tier>(args[ti + 1]) : Tier.Ultra;
        w.DayNight.dayLengthSec = 1e9f; w.DayNight.time = 0.42f; w.Weather.Force(Weather.Kind.Clear, true);
        var extra = cam.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
        UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset Urp() => (UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset)QualitySettings.renderPipeline;
        void Land(System.Action<Terrain> f) { foreach (var l in Island.Parts) f(l); }
        var off = new (string, System.Action)[]
        {
            ("all on", () => { }), ("all on again", () => { }), ("no MSAA", () => Urp().msaaSampleCount = 1), ("no SMAA", () => extra.antialiasing = 0), ("no post", () => extra.renderPostProcessing = false),
            ("no sun shadows", () => w.DayNight.sun.shadows = LightShadows.None), ("shadow map 2048", () => Urp().mainLightShadowmapResolution = 2048), ("no grass", () => Land(l => l.detailObjectDistance = 0f)),
            ("no trees", () => TreeField.Distance = 0f), ("trees to 1200 m", () => TreeField.Distance = 1200f), ("no land", () => Land(l => l.drawHeightmap = false)), ("land error 5", () => Land(l => l.heightmapPixelError = 5f)),
            ("no city tiles", () => w.Streamer.gameObject.SetActive(false)), ("no ultra water", () => Shader.DisableKeyword("APEX_ULTRA")), ("no traffic", () => w.Traffic.SetCount(0)), ("half pixels", () => Urp().renderScale *= 0.7f),
        };
        tiers.SetManual(tier); yield return new WaitForSecondsRealtime(3f);
        var sizes = new System.Collections.Generic.Dictionary<string, long>(); var big = new System.Collections.Generic.List<(long, string)>();
        foreach (var o in Resources.FindObjectsOfTypeAll<Object>())
        {
            long n = UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(o); string kind = o.GetType().Name; sizes.TryGetValue(kind, out long had); sizes[kind] = had + n;
            if (n > 1 << 20) big.Add((n, kind + " " + o.name));
        }
        foreach (var k in System.Linq.Enumerable.Take(System.Linq.Enumerable.OrderByDescending(sizes, k => k.Value), 12)) Log($"memory {k.Key}: {k.Value >> 20} MB");
        foreach (var (n, name) in System.Linq.Enumerable.Take(System.Linq.Enumerable.OrderByDescending(big, b => b.Item1), 40)) Log($"memory   {n >> 20} MB {name}");
        Log($"memory total: Unity {UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() >> 20} MB, reserved {UnityEngine.Profiling.Profiler.GetTotalReservedMemoryLong() >> 20} MB, scripts {System.GC.GetTotalMemory(false) >> 20} MB");
        foreach (var (place, at, look) in new[] { ("city", new Vector3(508f, 2.4f, 330f), new Vector3(500f, 14f, 500f)), ("country", new Vector3(1500f, 120f, -620f), new Vector3(500f, 20f, 400f)) })
            foreach (var (name, act) in off)
            {
                tiers.SetManual(tier); w.Streamer.gameObject.SetActive(true); Land(l => l.drawHeightmap = true);
                w.Car.SetRespawn(at + (look - at).normalized * 12f, Quaternion.identity); w.Car.GetComponent<Rigidbody>().isKinematic = true; w.Car.transform.position = at + Vector3.up * 40f;
                cam.transform.position = at; cam.transform.LookAt(look); yield return new WaitForSecondsRealtime(1f);
                act(); Application.targetFrameRate = -1; yield return new WaitForSecondsRealtime(1f);
                int f0 = Time.frameCount; float t0 = Time.realtimeSinceStartup; yield return new WaitForSecondsRealtime(2f);
                Log($"cost {place,-8} {name,-16} {(Time.realtimeSinceStartup - t0) * 1000f / (Time.frameCount - f0):0.0} ms");
            }
        tiers.SetManual(null);
    }

    // Phase 2 baseline: brake from 100 km/h on the private flat pad, the same way every time, before any tuning.
    // Run: -autotest <folder> -brakes [-brakecars 1,27] [-brakefps 30,60] [-trials 3]
    // Next to report.txt: brakes.csv (one row per stop) and brake_steps.csv (inputs and car state on every physics step).
    IEnumerator Brakes(GameObject pad, Vector3 spawn)
    {
        var w = World.I; var args = System.Environment.GetCommandLineArgs();
        int[] Ints(string flag, string fallback)
        {
            int k = System.Array.IndexOf(args, flag);
            return System.Array.ConvertAll((k >= 0 && k + 1 < args.Length ? args[k + 1] : fallback).Split(','), s => int.Parse(s.Trim()));
        }
        int[] cars = Ints("-brakecars", "1,27"), caps = Ints("-brakefps", "30,60");
        int trials = Mathf.Max(1, Ints("-trials", "3")[0]);
        var surfaces = new (string name, PhysicsMaterial mat, Weather.Kind kind)[]
        {
            ("dry tarmac", Surfaces.Asphalt, Weather.Kind.Clear), ("wet tarmac", Surfaces.Asphalt, Weather.Kind.Rain), ("gravel", Surfaces.Dirt, Weather.Kind.Clear),
        };
        const float StartSpeed = 100f / 3.6f, StopSpeed = 1f / 3.6f, Handover = 1f; // CarController turns the brake into reverse below 1 m/s
        var rows = new StringBuilder("car,class,surface,fps_target,fps_actual,trial,fixed_dt_s,wet,wind_ms,dist_to_3_6kmh_m,dist_to_1kmh_m,time_to_1kmh_s,widest_m,min_up,sliding_steps\n");
        var steps = new StringBuilder("car,surface,fps_target,trial,step,t_s,steer,throttle,brake,handbrake,speed_kmh,gear,x,z\n");
        var medians = new System.Collections.Generic.Dictionary<(int, string, int), float>();
        var actual = new System.Collections.Generic.Dictionary<int, float>();
        static float Median(System.Collections.Generic.List<float> v) { v.Sort(); int m = v.Count / 2; return v.Count == 0 ? -1f : v.Count % 2 == 1 ? v[m] : 0.5f * (v[m - 1] + v[m]); }

        Time.timeScale = 1f; int oldCap = Application.targetFrameRate;
        Log($"Brakes: pad {pad.transform.position}, spawn {spawn} heading +z, fixed step {Time.fixedDeltaTime * 1000f:0.0} ms, {trials} trials, cars {string.Join(",", cars)}, frame caps {string.Join(",", caps)}, assists {GameSettings.Assists}");
        foreach (int c in cars)
        {
            w.SpawnCar(c);
            var car = w.Car; var rb = car.GetComponent<Rigidbody>(); var spec = w.specs[Mathf.Clamp(c, 0, w.specs.Length - 1)];
            Log($"Brakes car {car.spec.displayName} ({car.spec.carClass}): mass {rb.mass:0} kg, grip front {car.spec.frontGrip:0.00} rear {car.spec.rearGrip:0.00}, garage engine {Garage.Level(spec, 0)} tyres {Garage.Level(spec, 1)} nitro {Garage.Level(spec, 2)}");
            foreach (int cap in caps)
            {
                Application.targetFrameRate = cap;
                foreach (var (surface, mat, kind) in surfaces)
                {
                    pad.GetComponent<Collider>().sharedMaterial = mat;
                    w.Weather.Force(kind, true);
                    w.Weather.enabled = false; // hold the wet film and the wind still for the whole set
                    var stops = new System.Collections.Generic.List<float>();
                    for (int trial = 1; trial <= trials; trial++)
                    {
                        car.SetRespawn(spawn, Quaternion.identity); car.Respawn();
                        for (float t = 0f; t < 1f; t += Time.deltaTime) { Drive(car, 0f, 0f, false); yield return null; }

                        // Hold exactly 100 km/h straight ahead for one second, so the gearbox, springs and tyres settle the same way each time.
                        Vector3 dir = Vector3.ProjectOnPlane(car.transform.forward, Vector3.up).normalized;
                        for (int k = 0; k < Mathf.RoundToInt(1f / Time.fixedDeltaTime); k++)
                        {
                            Drive(car, 0f, 0f, false);
                            rb.linearVelocity = dir * StartSpeed + Vector3.up * rb.linearVelocity.y;
                            rb.angularVelocity = Vector3.ProjectOnPlane(rb.angularVelocity, Vector3.up);
                            yield return new WaitForFixedUpdate();
                        }

                        // Full brake, no gas, no steering, one physics step at a time.
                        Vector3 p0 = rb.position, side = Vector3.Cross(Vector3.up, dir);
                        float d36 = -1f, d1 = -1f, t1 = -1f, widest = 0f, minUp = 1f; int n = 0, sliding = 0, f0 = Time.frameCount; float r0 = Time.realtimeSinceStartup;
                        while (n * Time.fixedDeltaTime < 15f)
                        {
                            car.steerInput = 0f; car.throttleInput = 0f; car.brakeInput = 1f; car.handbrake = false; car.nitroInput = false;
                            yield return new WaitForFixedUpdate();
                            n++;
                            Vector3 off = rb.position - p0;
                            float v = Vector3.Dot(rb.linearVelocity, dir), along = Vector3.Dot(off, dir);
                            widest = Mathf.Max(widest, Mathf.Abs(Vector3.Dot(off, side)));
                            minUp = Mathf.Min(minUp, (rb.rotation * Vector3.up).y);
                            foreach (var contact in car.Contacts) if (contact.on && contact.slip > 0.5f) { sliding++; break; }
                            steps.AppendLine(System.FormattableString.Invariant($"{spec.name},{surface},{cap},{trial},{n},{n * Time.fixedDeltaTime:0.000},{car.steerInput:0.00},{car.throttleInput:0.00},{car.brakeInput:0.00},{(car.handbrake ? 1 : 0)},{v * 3.6f:0.00},{car.Gear},{rb.position.x:0.00},{rb.position.z:0.00}"));
                            if (d36 < 0f && v <= Handover) d36 = along;
                            if (v <= StopSpeed) { d1 = along; t1 = n * Time.fixedDeltaTime; break; }
                        }
                        Drive(car, 0f, 0f, false); // let go before the brake turns into reverse
                        float fps = (Time.frameCount - f0) / Mathf.Max(0.001f, Time.realtimeSinceStartup - r0);
                        actual[cap] = actual.TryGetValue(cap, out float had) ? Mathf.Min(had, fps) : fps;
                        if (d1 >= 0f) stops.Add(d1);
                        rows.AppendLine(System.FormattableString.Invariant($"{spec.name},{car.spec.carClass},{surface},{cap},{fps:0.0},{trial},{Time.fixedDeltaTime:0.0000},{Weather.Wet:0.00},{Weather.Wind.magnitude:0.00},{d36:0.00},{d1:0.00},{t1:0.000},{widest:0.00},{minUp:0.00},{sliding}"));
                        File.WriteAllText(Path.Combine(outDir, "brakes.csv"), rows.ToString());
                        Log(d1 < 0f ? $"  {spec.name} {surface} {cap} FPS trial {trial}: did not stop within 15 s  FAILED"
                            : $"  {spec.name} {surface} {cap} FPS trial {trial}: {d1:0.00} m in {t1:0.00} s ({d36:0.00} m to 3.6 km/h), {fps:0} FPS, drifted {widest:0.00} m sideways, sliding on {sliding} of {n} steps{(minUp < 0.8f ? "  TIPPED" : "")}");
                    }
                    medians[(c, surface, cap)] = Median(stops);
                    Log($"Brakes {spec.name} {surface} at {cap} FPS: median {medians[(c, surface, cap)]:0.00} m over {stops.Count} stops");
                    File.WriteAllText(Path.Combine(outDir, "brake_steps.csv"), steps.ToString());
                }
                float dry = medians[(c, "dry tarmac", cap)], wet = medians[(c, "wet tarmac", cap)];
                Log($"Brakes {spec.name} at {cap} FPS: wet {wet:0.00} m vs dry {dry:0.00} m{(dry > 0f && wet > dry ? "  PASS" : "  FAILED (wet must stop longer than dry)")}");
            }
            if (caps.Length >= 2)
            {
                int lo = caps[0], hi = caps[^1];
                bool reached = actual.TryGetValue(hi, out float got) && got >= hi * 0.9f;
                foreach (var (surface, _, _) in surfaces)
                {
                    float a = medians[(c, surface, lo)], b = medians[(c, surface, hi)];
                    float pct = a > 0f ? 100f * Mathf.Abs(b - a) / a : -1f;
                    Log($"Brakes {spec.name} {surface}: {lo} FPS {a:0.00} m, {hi} FPS {b:0.00} m, difference {pct:0.0}%{(!reached ? $"  UNTESTED ({hi} FPS not reached, lowest {got:0} FPS)" : pct >= 0f && pct < 5f ? "  PASS" : "  FAILED (5% limit)")}");
                }
            }
        }
        w.Weather.enabled = true; w.Weather.Force(Weather.Kind.Clear, true);
        pad.GetComponent<Collider>().sharedMaterial = Surfaces.Asphalt;
        Application.targetFrameRate = oldCap; // the tier's own frame cap; the saved quality setting is never touched
    }

    IEnumerator Phase(CarController car, float secs, float steer, float gas, bool hand, string name)
    {
        float t0 = Time.time, maxAngle = 0f, minUp = 1f;
        while (Time.time - t0 < secs)
        {
            Drive(car, steer, gas, hand);
            maxAngle = Mathf.Max(maxAngle, Mathf.Abs(car.DriftAngle));
            minUp = Mathf.Min(minUp, car.transform.up.y);
            yield return null;
        }
        Log($"{name}: speed {car.SpeedKmh:0} km/h, max drift angle {maxAngle:0} deg, min upright {minUp:0.00}{(minUp < 0.5f ? "  <-- ROLLED" : "")}");
    }

    static void Drive(CarController car, float steer, float gas, bool hand)
    {
        car.steerInput = steer; car.throttleInput = gas; car.brakeInput = 0f; car.handbrake = hand; car.nitroInput = false;
    }

    void OnApplicationFocus(bool on) => Debug.Log($"[focus] {on} at {Time.realtimeSinceStartup:0.0}");

    // Drops a ray on five lanes every ~4.5 m: the road must be on top everywhere, with no steps.
    void CheckRoads()
    {
        int samples = 0, buried = 0, steps = 0;
        foreach (var road in Level.Roads)
            for (int lane = -2; lane <= 2; lane++)
            {
                var path = road.path; float width = road.width, prev = float.NaN;
                for (int i = 1; i < path.Count - 1; i++)
                {
                    Vector3 d = path[i + 1] - path[i - 1], p = path[i] + Vector3.Cross(Vector3.up, d).normalized * (lane * width * 0.2f);
                    if (p.x < 1016f && p.x > -16f && p.z < 1016f && p.z > -16f) { prev = float.NaN; continue; } // city streets take over
                    if (Level.OtherRoad(road, p, 16f)) { prev = float.NaN; continue; } // junctions: two roads overlap
                    samples++;
                    if (!Physics.Raycast(p + Vector3.up * 4f, Vector3.down, out var hit, 8f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || hit.collider.name != "Road")
                    { if (buried++ < 8) Log($"  road covered at {p} by {(hit.collider ? hit.collider.name : "nothing")}"); prev = float.NaN; continue; }
                    if (!float.IsNaN(prev) && Mathf.Abs(hit.point.y - prev) > 0.16f * d.magnitude * 0.5f + 0.1f && steps++ < 8) Log($"  step of {hit.point.y - prev:0.00} m at {p}");
                    prev = hit.point.y;
                }
            }
        Log($"Roads: {samples} points, {buried} covered, {steps} steps{(buried + steps > 0 ? "  FAILED" : "")}");
    }

    // Saved line by line, so a run that is closed early still leaves its results.
    void Log(string s) { log.AppendLine(s); Debug.Log("[AutoTest] " + s); File.WriteAllText(Path.Combine(outDir, "report.txt"), log.ToString()); }

    bool done;
    void OnApplicationQuit() { if (!done) Log($"CLOSED EARLY at {Time.realtimeSinceStartup:0} s: the window was closed from outside the test"); }
}

// Test-only: times the parts of a frame (physics, scripts, render) and logs the slow ones.
public class TreeContactProbe : MonoBehaviour
{
    public bool Hit { get; private set; }
    void OnCollisionEnter(Collision c) { if (c.collider.name == "Trunks") Hit = true; }
}

[DefaultExecutionOrder(-10000)]
public class FrameProbe : MonoBehaviour
{
    float tFixed = -1f, tUpdate, tLate, prevLate;
    int fixedSteps;
    void FixedUpdate() { if (tFixed < 0f) tFixed = Time.realtimeSinceStartup; fixedSteps++; }
    void Update() => tUpdate = Time.realtimeSinceStartup;
    void LateUpdate()
    {
        tLate = Time.realtimeSinceStartup;
        float start = tFixed >= 0f ? tFixed : tUpdate;
        float frame = tLate - prevLate;
        if (prevLate > 0f && frame > 0.1f)
            Debug.Log($"[probe] t={tLate:0.00} pos {Camera.main.transform.position} frame {frame * 1000f:0} ms: before physics (render/vsync of last frame) {(start - prevLate) * 1000f:0}, physics {fixedSteps} steps {(tFixed >= 0f ? (tUpdate - tFixed) * 1000f : 0f):0}, Update->LateUpdate {(tLate - tUpdate) * 1000f:0}");
        prevLate = tLate; tFixed = -1f; fixedSteps = 0;
    }
}
