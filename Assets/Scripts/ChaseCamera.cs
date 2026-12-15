using UnityEngine;

// Follows behind the car, swings slightly toward the travel direction in drifts,
// and widens the field of view with speed.
[RequireComponent(typeof(Camera))]
public class ChaseCamera : MonoBehaviour
{
    public CarController car;
    public float distance = 6.5f;
    public float height = 2.4f;

    static readonly Vector2[] Views = { new(6.5f, 2.4f), new(9f, 3.4f), new(4.5f, 1.7f) }; // (distance, height)
    int view;

    public void NextView()
    {
        view = (view + 1) % Views.Length;
        distance = Views[view].x;
        height = Views[view].y;
    }

    Camera cam;
    Vector3 lookDir, smoothVel;
    float previousSpeed, pullback;
    CarController tracked;
    int respawns;

    void Start()
    {
        cam = GetComponent<Camera>();
        lookDir = Flat(car.transform.forward);
        transform.position = car.transform.position - lookDir * distance + Vector3.up * height;
    }

    void LateUpdate()
    {
        if (!car || Time.deltaTime <= 0f) return;
        Transform t = car.transform;
        Vector3 fwd = Flat(t.forward);
        if (fwd == Vector3.zero) fwd = lookDir;
        bool snap = tracked != car || respawns != car.Respawns ||
                    (transform.position - t.position).sqrMagnitude > 900f;
        if (snap)
        {
            tracked = car;
            respawns = car.Respawns;
            lookDir = fwd;
            previousSpeed = car.Speed;
            pullback = 0f;
            smoothVel = Vector3.zero;
        }
        Vector3 travel = Flat(car.Velocity);
        Vector3 desired = car.Speed > 3f && travel != Vector3.zero ? Vector3.Slerp(fwd, travel, 0.35f) : fwd;
        lookDir = Vector3.Slerp(lookDir, desired, 1f - Mathf.Exp(-4f * Time.deltaTime));

        // Filter physics ticks before applying a bounded acceleration cue.
        float response = 1f - Mathf.Exp(-6f * Time.deltaTime);
        previousSpeed = Mathf.Lerp(previousSpeed, car.Speed, response);
        float cue = Mathf.Clamp((car.Speed - previousSpeed) * 0.19f, -0.28f, 0.4f);
        pullback = Mathf.Lerp(pullback, cue, response);
        float pace = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(car.Speed / 50f));
        Vector3 target = t.position - lookDir * (distance + pullback) + Vector3.up * height;
        transform.position = snap ? target : Vector3.SmoothDamp(transform.position, target, ref smoothVel, 0.08f);
        Vector3 focus = t.position + Vector3.up + travel * (pace * 1.35f);
        transform.rotation = Quaternion.LookRotation(focus - transform.position);

        float fov = 60f + Mathf.Clamp01(car.SpeedKmh / 200f) * 14f + (car.NitroActive ? 8f : 0f);
        cam.fieldOfView = snap ? fov : Mathf.Lerp(cam.fieldOfView, fov, 1f - Mathf.Exp(-3f * Time.deltaTime));
    }

    static Vector3 Flat(Vector3 v)
    {
        v.y = 0f;
        return v.sqrMagnitude > 0.0001f ? v.normalized : Vector3.zero;
    }
}
