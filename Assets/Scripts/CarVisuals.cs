using UnityEngine;

// On the redesigned car prefabs: switches the lamps from the car's state and keeps brake calipers from spinning with the wheels.
// Reads CarController, changes nothing in it. In the garage or a preview (no controller) the fields can be set by hand.
public class CarVisuals : MonoBehaviour
{
    public Transform[] wheels;      // Wheel_FL, FR, RL, RR: World moves them under the car root, these references stay valid
    public Transform[] calipers;    // one per wheel, child of it
    public Renderer[] lamps;        // body renderers that use the CarDetail material
    public int[] lampSlot;          // which material slot of each is CarDetail

    public bool hazard, highBeam, reverse; public int indicator; // -1 left, 1 right
    [Range(0, 1)] public float brake; [Range(0, 1)] public float night;

    static readonly int LampA = Shader.PropertyToID("_LampA"), LampB = Shader.PropertyToID("_LampB"), Night = Shader.PropertyToID("_ApexNight");
    CarController car; MaterialPropertyBlock block; Vector4 lastA = -Vector4.one, lastB;

    void Awake() => car = GetComponentInParent<CarController>();

    void LateUpdate()
    {
        if (car)
        {
            reverse = car.Speed < -0.4f; brake = car.handbrake || (car.brakeInput > 0.05f && !reverse) ? 1f : 0f; night = Shader.GetGlobalFloat(Night);
            for (int i = 0; i < wheels.Length; i++)
            {
                if (!wheels[i] || i >= calipers.Length || !calipers[i]) continue;
                Quaternion turn = wheels[i].localRotation; Vector3 axle = turn * Vector3.right; // the axle ignores spin, so it gives the steering angle alone
                calipers[i].localRotation = Quaternion.Inverse(turn) * Quaternion.Euler(0f, Mathf.Atan2(-axle.z, axle.x) * Mathf.Rad2Deg, 0f);
            }
        }
        Apply(Time.time);
    }

    public void Apply(float t)
    {
        float blink = Mathf.Repeat(t, 0.8f) < 0.45f ? 1f : 0f, on = night > 0.05f ? 1f : 0f;
        Vector4 a = new(1f, on, highBeam ? on : 0f, Mathf.Lerp(0.18f, 0.55f, on)), b = new(brake, reverse ? 1f : 0f, hazard || indicator < 0 ? blink : 0f, hazard || indicator > 0 ? blink : 0f);
        if (a == lastA && b == lastB) return;
        lastA = a; lastB = b; block ??= new MaterialPropertyBlock(); block.SetVector(LampA, a); block.SetVector(LampB, b);
        for (int i = 0; i < lamps.Length; i++) if (lamps[i]) lamps[i].SetPropertyBlock(block, lampSlot[i]);
    }
}
