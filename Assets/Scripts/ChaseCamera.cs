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

    void Start()
    {
        cam = GetComponent<Camera>();
        lookDir = Flat(car.transform.forward);
        transform.position = car.transform.position - lookDir * distance + Vector3.up * height;
    }

    void LateUpdate()
    {
        if (!car) return;
        Transform t = car.transform;
        Vector3 fwd = Flat(t.forward);
        Vector3 travel = Flat(car.Velocity);
        Vector3 desired = car.Speed > 3f && travel != Vector3.zero ? Vector3.Slerp(fwd, travel, 0.35f) : fwd;
        lookDir = Vector3.Slerp(lookDir, desired, 1f - Mathf.Exp(-4f * Time.deltaTime));

        Vector3 target = t.position - lookDir * distance + Vector3.up * height;
        if ((target - transform.position).sqrMagnitude > 900f) { transform.position = target; lookDir = fwd; } // respawn/teleport: snap
        transform.position = Vector3.SmoothDamp(transform.position, target, ref smoothVel, 0.08f);
        transform.rotation = Quaternion.LookRotation(t.position + Vector3.up - transform.position);

        float fov = 60f + Mathf.Clamp01(car.SpeedKmh / 200f) * 14f + (car.NitroActive ? 8f : 0f);
        cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, fov, 3f * Time.deltaTime);
    }

    static Vector3 Flat(Vector3 v)
    {
        v.y = 0f;
        return v.sqrMagnitude > 0.0001f ? v.normalized : Vector3.zero;
    }
}
