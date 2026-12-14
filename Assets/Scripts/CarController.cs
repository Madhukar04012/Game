using UnityEngine;

// Raycast-wheel car: each wheel is a ray (suspension spring + damper) plus a tyre that
// pushes against sideways sliding and applies drive/brake, all capped by a friction circle.
// Rear-wheel drive so throttle + handbrake can kick the tail out for drifts.
[RequireComponent(typeof(Rigidbody))]
public class CarController : MonoBehaviour
{
    [Header("Input (set by GameUI)")]
    public float steerInput;      // -1..1
    public float throttleInput;   // 0..1
    public float brakeInput;      // 0..1 (also reverses when stopped)
    public bool handbrake;

    [Header("Engine / brakes")]
    public float maxDriveForce = 8500f;
    public float topSpeed = 52f;          // m/s (~187 km/h)
    public float reverseTopSpeed = 12f;
    public float brakeForce = 15000f;
    public float handbrakeForce = 5000f;

    [Header("Tyres")]
    public float frontGrip = 1.15f;
    public float rearGrip = 1.0f;
    public float handbrakeRearGrip = 0.35f;

    [Header("Suspension")]
    public float springK = 38000f;
    public float damper = 4200f;
    public float restLength = 0.4f;
    public float wheelRadius = 0.34f;

    public Transform[] wheelVisuals = new Transform[4]; // FL, FR, RL, RR

    public float Speed { get; private set; }               // signed forward speed, m/s
    public float SpeedKmh => Mathf.Abs(Speed) * 3.6f;
    public float DriftAngle { get; private set; }          // degrees between nose and travel direction
    public int WheelsGrounded { get; private set; }
    public Vector3 Velocity => rb.linearVelocity;

    public Vector3 respawnPos;
    public Quaternion respawnRot = Quaternion.identity;

    public static readonly Vector3[] Anchors =
    {
        new(-0.8f, 0.3f, 1.35f), new(0.8f, 0.3f, 1.35f),
        new(-0.8f, 0.3f, -1.3f), new(0.8f, 0.3f, -1.3f),
    };

    Rigidbody rb;
    readonly float[] lastCompression = new float[4];
    readonly float[] spin = new float[4];
    float steer, flippedTimer;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        rb.mass = 1200f;
        rb.angularDamping = 0.5f;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        rb.centerOfMass = new Vector3(0f, 0.1f, 0.05f); // low COM keeps it from rolling over
        respawnPos = transform.position;
        respawnRot = transform.rotation;
    }

    void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime;
        Vector3 up = transform.up;
        Vector3 vel = rb.linearVelocity;
        Speed = Vector3.Dot(vel, transform.forward);
        Vector3 flatVel = Vector3.ProjectOnPlane(vel, up);
        DriftAngle = flatVel.magnitude > 4f ? Vector3.SignedAngle(transform.forward, flatVel, up) : 0f;

        steer = Mathf.MoveTowards(steer, steerInput, 4f * dt); // smooths digital touch buttons
        float steerAngle = steer * Mathf.Lerp(34f, 12f, Mathf.Abs(Speed) / topSpeed);

        bool reversing = Speed < 1f && brakeInput > 0.1f && throttleInput < 0.1f;
        float drive = reversing ? -brakeInput : throttleInput;
        float brake = reversing ? 0f : brakeInput;
        float cap = reversing ? reverseTopSpeed : topSpeed;
        float power = Mathf.Clamp01(1f - Mathf.Abs(Speed) / cap);
        float quarterMassPerStep = rb.mass * 0.25f / dt; // force that stops a wheel's share of mass in one step

        WheelsGrounded = 0;
        float maxLen = restLength + wheelRadius;
        for (int i = 0; i < 4; i++)
        {
            bool front = i < 2;
            Vector3 origin = transform.TransformPoint(Anchors[i]);

            if (!Physics.Raycast(origin, -up, out RaycastHit hit, maxLen, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                lastCompression[i] = 0f;
                UpdateWheelVisual(i, restLength, front ? steerAngle : 0f, Speed, dt);
                continue;
            }
            WheelsGrounded++;

            // Suspension
            float compression = maxLen - hit.distance;
            float compVel = (compression - lastCompression[i]) / dt;
            lastCompression[i] = compression;
            float load = Mathf.Max(0f, compression * springK + compVel * damper);
            rb.AddForceAtPosition(up * load, origin);

            // Tyre frame on the ground plane
            Quaternion steerRot = front ? Quaternion.AngleAxis(steerAngle, up) : Quaternion.identity;
            Vector3 fwd = Vector3.ProjectOnPlane(steerRot * transform.forward, hit.normal).normalized;
            Vector3 side = Vector3.Cross(hit.normal, fwd);
            Vector3 pv = rb.GetPointVelocity(hit.point);
            float vLat = Vector3.Dot(pv, side);
            float vLong = Vector3.Dot(pv, fwd);

            float mu = front ? frontGrip : (handbrake ? handbrakeRearGrip : rearGrip);
            float lat = -vLat * quarterMassPerStep * 0.5f;

            float lng = 0f;
            if (!front) lng += drive * maxDriveForce * 0.5f * power;
            float stopForce = Mathf.Abs(vLong) * quarterMassPerStep; // never brake past zero
            if (brake > 0f) lng -= Mathf.Sign(vLong) * Mathf.Min(brakeForce * 0.25f * brake, stopForce);
            if (handbrake && !front) lng -= Mathf.Sign(vLong) * Mathf.Min(handbrakeForce * 0.5f, stopForce);
            lng -= vLong * 25f; // rolling resistance

            // Friction circle: drive + cornering share the same grip budget
            Vector2 f = new(lat, lng);
            float grip = load * mu;
            if (f.sqrMagnitude > grip * grip) f = f.normalized * grip;
            rb.AddForceAtPosition(side * f.x + fwd * f.y, hit.point);

            UpdateWheelVisual(i, hit.distance - wheelRadius, front ? steerAngle : 0f, vLong, dt);
        }

        // Aero drag + a little downforce
        rb.AddForce(-vel * vel.magnitude * 0.35f);
        if (WheelsGrounded > 0) rb.AddForce(-up * Speed * Speed * 1.5f);

        // Auto-recover when flipped or fallen into the sea
        flippedTimer = (up.y < 0.3f && vel.magnitude < 3f) ? flippedTimer + dt : 0f;
        if (flippedTimer > 2f || transform.position.y < -5f) Respawn();
    }

    void UpdateWheelVisual(int i, float drop, float steerDeg, float vLong, float dt)
    {
        Transform w = wheelVisuals[i];
        if (!w) return;
        spin[i] = (spin[i] + vLong / wheelRadius * Mathf.Rad2Deg * dt) % 360f;
        w.localPosition = Anchors[i] + Vector3.down * drop;
        w.localRotation = Quaternion.Euler(spin[i], steerDeg, 0f);
    }

    public void SetRespawn(Vector3 pos, Quaternion rot)
    {
        respawnPos = pos;
        respawnRot = rot;
    }

    public void Respawn()
    {
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        Vector3 p = respawnPos + Vector3.up * 0.8f;
        rb.position = p;
        rb.rotation = respawnRot;
        transform.SetPositionAndRotation(p, respawnRot);
        flippedTimer = 0f;
        steer = 0f;
    }
}
