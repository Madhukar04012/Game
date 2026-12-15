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

        for (int c = 0; c < w.specs.Length; c++)
        {
            w.SpawnCar(c);
            CarController car = w.Car;
            car.SetRespawn(testSpawn, Quaternion.identity);
            car.Respawn();
            yield return new WaitForSeconds(1.5f);
            Log($"== {car.spec.displayName} ({car.spec.carClass}) wheelsGrounded={car.WheelsGrounded} y={car.transform.position.y:0.00}");

            // Launch: time to 100 km/h, speed after 8 s
            float t0 = Time.time, t100 = -1f;
            while (Time.time - t0 < 8f)
            {
                Drive(car, 0f, 1f, false);
                if (t100 < 0f && car.SpeedKmh >= 100f) t100 = Time.time - t0;
                yield return null;
            }
            Log($"0-100 km/h: {(t100 < 0 ? "not reached" : t100.ToString("0.0") + " s")}, speed after 8 s: {car.SpeedKmh:0} km/h");
            ScreenCapture.CaptureScreenshot(Path.Combine(outDir, $"{c}_{car.spec.name}_launch.png"));

            // Steady corner: max drift angle, roll-overs
            yield return Phase(car, 3f, 0.6f, 1f, false, "corner (full gas)");
            // Handbrake drift
            yield return Phase(car, 1f, 0.5f, 1f, true, "handbrake flick");
            yield return Phase(car, 2f, -0.2f, 1f, false, "hold drift");
            ScreenCapture.CaptureScreenshot(Path.Combine(outDir, $"{c}_{car.spec.name}_drift.png"));
            yield return Phase(car, 2f, 0f, 0f, false, "recover");
        }

        // Low-end check: force Lite tier and measure frame rate (limited to 30 by the tier)
        var tiers = FindAnyObjectByType<TierManager>();
        tiers.SetManual(Tier.Lite);
        yield return new WaitForSeconds(4f);
        float s = Time.unscaledTime; int f = Time.frameCount;
        yield return new WaitForSeconds(3f);
        Log($"Lite tier FPS: {(Time.frameCount - f) / (Time.unscaledTime - s):0}");
        ScreenCapture.CaptureScreenshot(Path.Combine(outDir, "lite.png"));
        tiers.SetManual(null);
        yield return null;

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
