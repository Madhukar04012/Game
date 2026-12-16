using UnityEngine;

// One file per car (Assets/Resources/Cars). Tweak numbers in the Inspector; no code needed for a new car.
[CreateAssetMenu(menuName = "Apex Coast/Car Spec")]
public class CarSpec : ScriptableObject
{
    public enum Body { Hatch, Coupe, Muscle }

    public string displayName = "New Car";
    public string carClass = "C Sport";
    public Body body = Body.Coupe;
    public Color paint = Color.red;
    // Loaded when the car appears, so 60 models never sit in memory together. "01_VexaCoupe" uses CarModels/VexaCoupe; primitives if missing.
    public GameObject Model => held ? held : name.Length > 3 ? Resources.Load<GameObject>("CarModels/" + name.Substring(3)) : null;

    // Rivals and traffic: load in the background first, so a car arriving on the road does not cost a frame.
    GameObject held; ResourceRequest loading;
    public bool Ready => loading == null || held || loading.isDone;
    public void Preload()
    {
        if (loading != null || name.Length <= 3) return;
        var r = loading = Resources.LoadAsync<GameObject>("CarModels/" + name.Substring(3));
        r.completed += _ => { if (loading == r) held = (GameObject)r.asset; };
    }
    public void Release() { held = null; loading = null; }

    [Header("Chassis")]
    public float mass = 1200f;
    public float halfTrack = 0.8f;      // wheel distance from centre, sideways
    public float frontAxle = 1.35f;     // wheel z positions
    public float rearAxle = -1.3f;

    [Header("Engine")]
    public float driveForce = 8500f;
    public float topSpeed = 52f;        // m/s
    [Range(0, 1)] public float rearDriveShare = 1f; // 1 = RWD, 0 = FWD, 0.5 = AWD
    public float nitroBoost = 0.5f;     // extra drive force while nitro is on

    [Header("Tyres")]
    public float frontGrip = 1.15f;
    public float rearGrip = 1f;
    public float peakSlip = 8f;         // slip angle (deg) where grip peaks
    public float slideGrip = 0.75f;     // share of grip left when fully sliding

    [Header("Suspension")]
    public float springK = 38000f;
    public float damper = 4200f;
    public float restLength = 0.4f;
    public float wheelRadius = 0.34f;
}
