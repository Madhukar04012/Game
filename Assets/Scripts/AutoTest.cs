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
        gameObject.AddComponent<FrameProbe>();
        RaceManager.SaveRecords = false;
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
        pad.transform.position = new Vector3(2000f, -0.48f, 2000f);
        pad.transform.localScale = new Vector3(800f, 1f, 800f);
        pad.GetComponent<Collider>().sharedMaterial = Surfaces.Asphalt;
        Vector3 testSpawn = new(2000f, 0.6f, 1650f);
        var ui = FindAnyObjectByType<GameUI>();
        ui.enabled = false; // test drives the car instead of touch / keyboard

        var args = System.Environment.GetCommandLineArgs();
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

        // World tour per tier: jump the car along the highway and through the city, measure FPS, worst frame
        // (tile streaming hitches) and how many tiles are loaded. Screenshots at a few landmarks.
        var tiers = FindAnyObjectByType<TierManager>();
        var path = Level.HighwayPath;
        var stops = new System.Collections.Generic.List<(Vector3 pos, Vector3 dir, string shot)>
        {
            (Level.SpawnPos, Vector3.forward, "spawn"),
            (new Vector3(500f, 0.6f, 410f), Vector3.forward, "downtown"),
            (new Vector3(200f, 0.6f, -140f), Vector3.forward, "driftzone"),
            (new Vector3(-150f, 0.6f, 300f), new Vector3(-0.6f, 0f, 1f), "trail"),
            (new Vector3(200f, 0.6f, 900f), Vector3.right, null),
        };
        for (int k = 0; k < path.Count - 1; k += 8)
        {
            Vector3 d = path[k + 1] - path[k];
            bool bridge = path[k].y > 5f;
            stops.Add((path[k] + Vector3.up * 0.6f, new Vector3(d.x, 0f, d.z), bridge && !stops.Exists(x => x.shot == "bridge") ? "bridge" : null));
        }
        foreach (Tier tier in new[] { Tier.High, Tier.Lite })
        {
            tiers.SetManual(tier);
            yield return new WaitForSeconds(1f);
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
                    frames++; time += Time.unscaledDeltaTime; worst = Mathf.Max(worst, Time.unscaledDeltaTime);
                    if (Time.unscaledDeltaTime > 0.1f) Log($"  slow frame {Time.unscaledDeltaTime * 1000f:0} ms at {pos} ({Time.unscaledTime - t0:0.0} s after teleport), tiles {w.Streamer.LoadedCount}");
                    maxTiles = Mathf.Max(maxTiles, w.Streamer.LoadedCount);
                }
                if (shot != null) { ScreenCapture.CaptureScreenshot(Path.Combine(outDir, $"{tier}_{shot}.png")); yield return null; yield return null; } // keep PNG saving out of the timing
            }
            Log($"{tier} tour: {stops.Count} stops, avg {frames / time:0} FPS, worst frame {worst * 1000f:0} ms, max tiles {maxTiles}, traffic {w.Traffic.Count}");
        }
        // Looks: night, rain, fog in downtown on High
        tiers.SetManual(Tier.High);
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

        // AI race: the player car is driven by the same AI through the sprint against 3 rivals
        {
            var race = w.Race; var p = race.path;
            Vector3 d0 = p[1] - p[0];
            w.Car.SetRespawn(p[0], Quaternion.LookRotation(new Vector3(d0.x, 0f, d0.z)));
            w.Car.Respawn();
            yield return new WaitForSeconds(0.5f);
            var me = w.Car.gameObject.AddComponent<AIDriver>();
            me.car = w.Car; me.path = p;
            int r0 = CarController.TotalRespawns, mine0 = w.Car.Respawns;
            float t0 = Time.time; bool shot = false;
            while (Time.time - t0 < 200f && race.LastPlace == 0)
            {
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
            Log($"Sound: peak {peak:0.00}{(peak < 0.01f || peak > 0.99f ? "  FAILED" : "")} (first read {first:0.00}, clip {clipPeak:0.00}, listener volume {AudioListener.volume:0.0}, focused {Application.isFocused}, playing {src.isPlaying}, volume {src.volume:0.00}, sample {src.timeSamples}, dsp {AudioSettings.dspTime:0.0} s of {Time.realtimeSinceStartup:0.0})");
            int mine = w.Car.Respawns - mine0;
            Log(race.LastPlace == 0 ? $"AI race: did not finish in 200 s (path index {me.Index}/{p.Count}, {race.Status.Replace("\n", " ")})"
                : $"AI race: finished {race.LastPlace} of {RaceManager.Rivals + 1} in {race.LastTime:0.0} s; player respawns {mine}, rival respawns {CarController.TotalRespawns - r0 - mine}");
            Destroy(me);
        }

        GameSettings.Scheme = oldScheme; GameSettings.Car = oldCar;
        File.WriteAllText(Path.Combine(outDir, "report.txt"), log.ToString());
        yield return new WaitForSeconds(1f);
        Application.Quit();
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

    void Log(string s) { log.AppendLine(s); Debug.Log("[AutoTest] " + s); }
}

// Test-only: times the parts of a frame (physics, scripts, render) and logs the slow ones.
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
