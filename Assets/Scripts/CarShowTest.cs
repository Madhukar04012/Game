#if UNITY_STANDALONE || UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

// Hands-free check of the redesigned cars inside the real game: ApexCoast.exe -carshow <folder> [-tier High].
// Drives, steers, brakes and photographs each car, then quits. The player's saved car, paint and controls are put back.
public class CarShowTest : MonoBehaviour
{
    static readonly string[] Ids = { "VexaGT", "OrinStradale", "TaigaTrekker" };
    string dir; readonly StringBuilder log = new(); int failed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Begin() { var a = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(a, "-carshow"); if (i >= 0 && i + 1 < a.Length) new GameObject("CarShowTest").AddComponent<CarShowTest>().dir = a[i + 1]; }

    void Log(string s) { log.AppendLine(s); Debug.Log("[carshow] " + s); }
    void Check(bool ok, string s) { Log((ok ? "pass  " : "FAIL  ") + s); if (!ok) failed++; }
    IEnumerator Shot(string n) { ScreenCapture.CaptureScreenshot(Path.Combine(dir, n + ".png")); yield return null; yield return null; }

    IEnumerator Start()
    {
        Directory.CreateDirectory(dir); Application.runInBackground = true; RaceManager.SaveRecords = false; TierManager.Pinned = true; while (!World.I || !World.I.Car) yield return null;
        var w = World.I; var args = System.Environment.GetCommandLineArgs(); int ti = System.Array.IndexOf(args, "-tier"); var tiers = FindAnyObjectByType<TierManager>(); var scheme = GameSettings.Scheme; int oldCar = GameSettings.Car;
        tiers.SetManual(ti > 0 ? System.Enum.Parse<Tier>(args[ti + 1]) : Tier.High); GameSettings.Scheme = ControlScheme.Pro; while (!FindAnyObjectByType<GameUI>()) yield return null; FindAnyObjectByType<GameUI>().enabled = false; foreach (var c in FindObjectsByType<Canvas>()) c.enabled = false; w.DayNight.dayLengthSec = 1e9f;
        var cam = Camera.main; var chase = cam.GetComponent<ChaseCamera>(); chase.OrbitMode = false; for (int i = 0; i < 3; i++) yield return null; var road = Level.Named("Desert Road") ?? Level.Roads.OrderByDescending(r => r.path.Count).First(); Log("road: " + road.name); int at = (int)(road.path.Count * 0.3f); Vector3 fwd = (road.path[at + 1] - road.path[at]).normalized, spot = road.path[at];
        void Drive(float steer, float gas, float brake) { var c = w.Car; c.steerInput = steer; c.throttleInput = gas; c.brakeInput = brake; c.handbrake = false; c.nitroInput = false; }
        IEnumerator Run(float sec, float steer, float gas, float brake) { for (float t = 0; t < sec; t += Time.deltaTime) { Drive(steer, gas, brake); yield return null; } }
        IEnumerator Orbit(string n, Vector3 local, float look, float fov) { chase.enabled = false; float f0 = cam.fieldOfView; for (int i = 0; i < 25; i++) { Drive(0, 0, 0); cam.fieldOfView = fov; cam.transform.position = w.Car.transform.TransformPoint(local); cam.transform.LookAt(w.Car.transform.position + Vector3.up * look); yield return null; } yield return Shot(n); cam.fieldOfView = f0; chase.enabled = true; }

        foreach (var id in Ids)
        {
            int ix = System.Array.FindIndex(w.specs, s => s.name.EndsWith("_" + id)); if (ix < 0) { Check(false, id + " is in the catalogue"); continue; }
            var spec = w.specs[ix]; int paint = Garage.PaintOf(spec); Garage.SetPaint(spec, 0); w.DayNight.time = 0.42f; w.Weather.Force(Weather.Kind.Clear, true); float t0 = Time.realtimeSinceStartup; w.SpawnCar(ix); Log($"== {spec.displayName}: spawned in {(Time.realtimeSinceStartup - t0) * 1000:0} ms");
            w.Car.SetRespawn(spot, Quaternion.LookRotation(fwd)); w.Car.Respawn(); yield return Run(2.5f, 0, 0, 0); var cv = w.Car.GetComponentInChildren<CarVisuals>(); Check(cv, "new visuals are on the car"); if (!cv) continue;
            Check(w.Car.WheelsGrounded == 4, $"wheels on the ground: {w.Car.WheelsGrounded}"); float gap = cv.wheels.Max(x => Mathf.Abs(x.position.y - spec.wheelRadius - Ground(x.position))); Check(gap < 0.06f, $"tyres meet the road within {gap * 100:0.0} cm");
            yield return Orbit(id + "_front", new(-3.2f, 1.3f, 5.0f), 0.2f, 42); yield return Orbit(id + "_rear", new(3.0f, 1.5f, -5.2f), 0.2f, 42); yield return Run(0.6f, 0, 0, 0); yield return Shot(id + "_chase");
            yield return Run(3f, 0, 1, 0); var r0 = cv.wheels[0].localRotation; float spin = 0; for (int i = 0; i < 6; i++) { Drive(0, 1, 0); yield return null; spin = Mathf.Max(spin, Quaternion.Angle(cv.wheels[0].localRotation, r0)); } Check(w.Car.SpeedKmh > 40 && spin > 5f, $"drives off ({w.Car.SpeedKmh:0} km/h after 3 s) and the wheels turn"); Check(cv.brake == 0, "brake lights off under power");
            yield return Run(0.5f, 0.6f, 0.4f, 0); yield return new WaitForEndOfFrame(); float up = cv.calipers.Min(c => Vector3.Dot(c.up, w.Car.transform.up)), steer = Mathf.DeltaAngle(0, (Quaternion.Inverse(w.Car.transform.rotation) * cv.calipers[0].rotation).eulerAngles.y); Check(up > 0.99f && Mathf.Abs(steer) > 2, $"front calipers steer ({steer:0} deg) and no caliper spins (upright {up:0.000})");
            yield return Run(0.5f, 0, 0, 1); Check(cv.brake == 1, "brake lights on while braking"); yield return Shot(id + "_braking"); for (float t = 0; t < 6 && w.Car.Speed > 0.3f; t += Time.deltaTime) { Drive(0, 0, 1); yield return null; } yield return Run(1.8f, 0, 0, 1); Check(cv.reverse, $"reverse lamp on when backing up ({w.Car.Speed:0.0} m/s)");
            w.DayNight.time = 0.95f; w.Car.Respawn(); yield return Run(2f, 0, 0, 0); Check(cv.night > 0.05f, "lamps switch to night"); yield return Orbit(id + "_night_front", new(-3.2f, 1.3f, 5.0f), 0.2f, 42); yield return Run(0.6f, 0, 0.4f, 0); yield return Shot(id + "_night_chase");
            w.DayNight.time = 0.42f; w.Weather.Force(Weather.Kind.Rain, true); w.Car.Respawn(); yield return Run(2.5f, 0, 0, 0); yield return Orbit(id + "_rain", new(3.0f, 1.5f, -5.2f), 0.2f, 42); w.Weather.Force(Weather.Kind.Clear, true);
            Garage.SetPaint(spec, 2); w.SpawnCar(ix); yield return null; var m = w.Car.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).First(x => x && x.name.EndsWith("_Paint")); Check(Garage.PaintOf(spec) == 2 && m.GetColor("_BaseColor") != spec.Model.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).First(x => x.name.EndsWith("_Paint")).GetColor("_BaseColor"), "garage colour is kept and shown on the car"); w.Car.Respawn(); yield return Run(1.5f, 0, 0, 0); yield return Orbit(id + "_repaint", new(-3.2f, 1.3f, 5.0f), 0.2f, 42); Garage.SetPaint(spec, paint);
        }
        // frame time with the same view: old-style car against each new one
        foreach (var id in new[] { "VexaCoupe" }.Concat(Ids))
        {
            int ix = System.Array.FindIndex(w.specs, s => s.name.EndsWith("_" + id)); if (ix < 0) continue; w.SpawnCar(ix); w.Car.SetRespawn(spot, Quaternion.LookRotation(fwd)); w.Car.Respawn(); yield return Run(2f, 0, 0, 0); int n = 0; float t = 0, worst = 0;
            while (t < 4) { Drive(0, 0, 0); t += Time.unscaledDeltaTime; worst = Mathf.Max(worst, Time.unscaledDeltaTime); n++; yield return null; } Log($"frame time with {id}: {t / n * 1000:0.00} ms average, {worst * 1000:0.0} ms worst ({tiers.Current}, {SystemInfo.graphicsDeviceName})");
        }
        // every car in turn: the models of earlier cars must not pile up in memory
        int Meshes() => Resources.FindObjectsOfTypeAll<Mesh>().Length; float Mb() => UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / 1048576f;
        w.SpawnCar(0); yield return Run(2f, 0, 0, 0); int m0 = Meshes(); float mb0 = Mb(), slow = 0; string slowest = "";
        for (int i = 1; i < w.specs.Length; i++) { float t = Time.realtimeSinceStartup; w.SpawnCar(i); t = Time.realtimeSinceStartup - t; if (t > slow) { slow = t; slowest = w.specs[i].name; } yield return Run(0.3f, 0, 0, 0); }
        w.SpawnCar(0); yield return Run(2f, 0, 0, 0); Check(Meshes() < m0 + 100, $"all {w.specs.Length} cars in turn: {m0} meshes and {mb0:0.0} MB before, {Meshes()} meshes and {Mb():0.0} MB after, slowest switch {slow * 1000:0} ms ({slowest})");
        GameSettings.Scheme = scheme; GameSettings.Car = oldCar; Log(failed == 0 ? "ALL PASS" : failed + " FAILED"); File.WriteAllText(Path.Combine(dir, "report.txt"), log.ToString()); Application.Quit();
    }
    static float Ground(Vector3 p) => Physics.Raycast(p + Vector3.up * 0.5f, Vector3.down, out var h, 4f, ~(1 << 2)) ? h.point.y : p.y;
}
#endif
