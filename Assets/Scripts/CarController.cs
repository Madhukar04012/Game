using UnityEngine;

// Raycast-wheel car driven by a CarSpec. Each wheel: suspension spring + damper, a tyre with a
// slip-angle grip curve (grip rises, peaks, then falls off into a slide), drive/brake forces,
// all capped by a friction circle and scaled by the surface under it.
[RequireComponent(typeof(Rigidbody))]
public class CarController : MonoBehaviour
{
    [Header("Input (set by GameUI)")]
    public float steerInput;      // -1..1
    public float throttleInput;   // 0..1
    public float brakeInput;      // 0..1 (also reverses when stopped)
    public bool handbrake;
    public bool nitroInput;
    public bool assists = true;

    public CarSpec spec;
    public Transform[] wheelVisuals = new Transform[4]; // FL, FR, RL, RR
    public Vector3[] anchors = new Vector3[4];

    public float Speed { get; private set; }               // signed forward speed, m/s
    public float SpeedKmh => Mathf.Abs(Speed) * 3.6f;
    public float DriftAngle { get; private set; }          // degrees between nose and travel direction
    public int WheelsGrounded { get; private set; }
    public float Nitro { get; private set; } = 0.5f;       // 0..1
    public bool NitroActive { get; private set; }
    public Vector3 Velocity => rb.linearVelocity;

    public Vector3 respawnPos;
    public Quaternion respawnRot = Quaternion.identity;

    const float ReverseTopSpeed = 12f, BrakeForce = 15000f, HandbrakeForce = 5000f;

    // What each wheel touches, for CarFx (spray, dust, marks) and sound
    public struct Contact { public bool on; public Ground kind; public float slip, water; public Vector3 point, normal; } // slip 0 rolling .. 1 sliding
    public readonly Contact[] Contacts = new Contact[4];

    Rigidbody rb;
    const float AntiRoll = 9000f; // N per metre of left/right difference: keeps the body flat but lets it lean a little
    readonly float[] lateralSlip = new float[4];
    readonly float[] wheelspin = new float[4];
    readonly float[] lastCompression = new float[4];
    readonly Ground[] wheelGround = new Ground[4];
    readonly float[] loads = new float[4];
    readonly RaycastHit[] wheelHits = new RaycastHit[4];
    readonly float[] spin = new float[4];
    float steer, flippedTimer, sinceHandbrake = 9f, frontSlip;
    bool driftMode; // true from a handbrake flick until the car straightens out

    public void Init(CarSpec s)
    {
        spec = s;
        rb = GetComponent<Rigidbody>();
        rb.mass = s.mass;
        rb.angularDamping = 0.5f;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        rb.centerOfMass = new Vector3(0f, 0.1f, (s.frontAxle + s.rearAxle) * 0.5f); // low COM keeps it from rolling over
        anchors[0] = new Vector3(-s.halfTrack, 0.3f, s.frontAxle);
        anchors[1] = new Vector3(s.halfTrack, 0.3f, s.frontAxle);
        anchors[2] = new Vector3(-s.halfTrack, 0.3f, s.rearAxle);
        anchors[3] = new Vector3(s.halfTrack, 0.3f, s.rearAxle);
        respawnPos = transform.position;
        respawnRot = transform.rotation;
    }

    // Effective gearing calibrated to each catalogue top speed. Shift hysteresis
    // prevents hunting when the driver holds a constant speed on a slope.
    static readonly float[] GearLimit = { 0.16f, 0.30f, 0.47f, 0.67f, 1f };
    int gearIndex;
    float shiftLeft;
    public float EngineRev { get; private set; } = 0.15f;
    public int Gear { get; private set; } = 1;

    float Transmission(float dt, bool reverse)
    {
        if (reverse || Speed < -1f)
        {
            gearIndex = 0;
            shiftLeft = 0f;
            Gear = -1;
            EngineRev = Mathf.Clamp(Mathf.Abs(Speed) / ReverseTopSpeed, 0.15f, 1f);
            return 1f;
        }
        float fraction = Mathf.Max(0f, Speed) / Mathf.Max(1f, spec.topSpeed);
        shiftLeft = Mathf.Max(0f, shiftLeft - dt);
        if (shiftLeft <= 0f)
        {
            int old = gearIndex;
            if (gearIndex < GearLimit.Length - 1 && fraction > GearLimit[gearIndex]) gearIndex++;
            else if (gearIndex > 0 && fraction < 0.78f * GearLimit[gearIndex - 1]) gearIndex--;
            if (old != gearIndex) shiftLeft = 0.16f;
        }
        Gear = gearIndex + 1;
        EngineRev = Mathf.Clamp(fraction / GearLimit[gearIndex], 0.15f, 1f);
        float offPeak = EngineRev - 0.65f;
        float torque = 1.035f - 0.32f * offPeak * offPeak;
        return torque * (1f - 0.32f * Mathf.Sin(Mathf.PI * shiftLeft / 0.16f));
    }

    void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime;
        Vector3 up = transform.up;
        Vector3 vel = rb.linearVelocity;
        Speed = Vector3.Dot(vel, transform.forward);
        Vector3 flatVel = Vector3.ProjectOnPlane(vel, up);
        DriftAngle = flatVel.magnitude > 4f ? Vector3.SignedAngle(transform.forward, flatVel, up) : 0f;
        bool sliding = Speed > 5f && Mathf.Abs(DriftAngle) > 8f;
        sinceHandbrake = handbrake ? 0f : sinceHandbrake + dt;
        if (handbrake && Speed > 8f) driftMode = true;
        else if (Mathf.Abs(DriftAngle) < 5f || Speed < 5f) driftMode = false;

        // Steering (+ assist: gentle automatic counter-steer while sliding)
        float steerTarget = steerInput;
        if (assists && sliding) steerTarget = Mathf.Clamp(steerTarget + Mathf.Clamp(DriftAngle / 35f, -0.6f, 0.6f), -1f, 1f);
        steer = Mathf.MoveTowards(steer, steerTarget, 4f * dt); // smooths digital touch buttons
        // Speed-sensitive steering: ~32 deg when parking, ~7 deg at 100 km/h, so fast corners don't spin the car
        float steerAngle = steer * 32f / (1f + Mathf.Abs(Speed) / 8f);

        // Nitro: drains while held, refills from drifting and slowly over time
        NitroActive = nitroInput && Nitro > 0.02f && Speed > 2f;
        if (NitroActive) Nitro -= 0.25f * dt;
        else Nitro += (sliding ? 0.12f : 0.015f) * dt;
        Nitro = Mathf.Clamp01(Nitro);

        bool reversing = Speed < 1f && brakeInput > 0.1f && throttleInput < 0.1f;
        float drive = reversing ? -brakeInput : throttleInput;
        float brake = reversing ? 0f : brakeInput;
        if (assists && !reversing)
        {
            if (!driftMode && Mathf.Abs(DriftAngle) > 15f) drive *= 0.4f;                     // traction control
            if (frontSlip > spec.peakSlip * 1.6f && Speed > 20f) { drive *= 0.3f; brake = Mathf.Max(brake, 0.2f); } // corner assist
        }
        float top = reversing ? ReverseTopSpeed : spec.topSpeed * (NitroActive ? 1.15f : 1f);
        float sr = Mathf.Abs(Speed) / top;
        float power = Mathf.Clamp01(1f - sr * sr) * (NitroActive ? 1f + spec.nitroBoost : 1f);
        power *= Transmission(dt, reversing);
        float coast = !reversing && Speed > 2f && throttleInput < 0.05f ? EngineRev * 0.055f : 0f;
        float quarterMassPerStep = rb.mass * 0.25f / dt; // force that stops a wheel's share of mass in one step

        WheelsGrounded = 0;
        frontSlip = 0f;
        float maxLen = spec.restLength + spec.wheelRadius;
        for (int i = 0; i < 4; i++)
        {
            bool front = i < 2;
            Vector3 origin = transform.TransformPoint(anchors[i]);

            if (!Physics.Raycast(origin, -up, out wheelHits[i], maxLen, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                lastCompression[i] = lateralSlip[i] = 0f; Contacts[i].on = false;
                UpdateWheelVisual(i, spec.restLength, front ? steerAngle : 0f, Speed, dt);
                continue;
            }
            WheelsGrounded++;

            RaycastHit hit = wheelHits[i];
            wheelGround[i] = Surfaces.Kind(hit); var feel = Surfaces.Get(wheelGround[i]);
            float bump = (Mathf.PerlinNoise(hit.point.x * 0.45f + 900f, hit.point.z * 0.45f + 900f) - 0.5f) * 2f * feel.rough; // the small bumps the terrain mesh is too coarse to have
            float compression = Mathf.Max(0f, maxLen - hit.distance + bump);
            float compVel = (compression - lastCompression[i]) / dt;
            lastCompression[i] = compression;
            Contacts[i].on = true;
            // Progressive bump stops near full travel and slower rebound.
            float travel = compression / Mathf.Max(0.01f, spec.restLength);
            float bottom = Mathf.InverseLerp(0.76f, 1f, travel);
            float spring = compression * spec.springK * (1f + 0.32f * bottom * bottom);
            float damping = spec.damper * (compVel < 0f ? 1.11f : 0.96f);
            loads[i] = Mathf.Max(0f, spring + compVel * damping);
        }

        // Sample both sides before transferring load. Never transfer more than
        // the unloading wheel carries, or the bar adds energy on sharp bumps.
        for (int i = 0; i < 4; i++)
        {
            if (!Contacts[i].on) continue;
            int other = i ^ 1;
            float transfer = Contacts[other].on
                ? Mathf.Clamp((lastCompression[i] - lastCompression[other]) * AntiRoll, -loads[i], loads[other])
                : 0f;
            float load = loads[i] + transfer;
            bool front = i < 2;
            Vector3 origin = transform.TransformPoint(anchors[i]);
            RaycastHit hit = wheelHits[i];
            Ground kind = wheelGround[i];
            var feel = Surfaces.Get(kind);
            rb.AddForceAtPosition(up * load, origin);

            // Tyre frame on the ground plane
            Quaternion steerRot = front ? Quaternion.AngleAxis(steerAngle, up) : Quaternion.identity;
            Vector3 fwd = Vector3.ProjectOnPlane(steerRot * transform.forward, hit.normal).normalized;
            Vector3 side = Vector3.Cross(hit.normal, fwd);
            Vector3 pv = rb.GetPointVelocity(hit.point);
            float vLat = Vector3.Dot(pv, side);
            float vLong = Vector3.Dot(pv, fwd);
            float water = kind == Ground.Asphalt ? Weather.PuddleAt(hit.point) : 0f;
            float surfGrip = Mathf.Lerp(feel.grip, feel.wetGrip, Weather.Wet);
            surfGrip *= 1f - 0.5f * water * Mathf.InverseLerp(16f, 42f, Mathf.Abs(Speed)); // aquaplaning: the tyre floats up on deep water at speed
            surfGrip *= Mathf.Clamp(1.12f - 0.12f * load / (rb.mass * 2.45f), 0.75f, 1.1f);   // an overloaded tyre gives less grip per kilo, so weight shifts matter

            // Lateral: grip curve over slip angle, never more than what stops the sideways slide.
            // Loose ground peaks later and lets go gently; tarmac bites early and drops off.
            float mu = (front ? spec.frontGrip : (handbrake ? spec.rearGrip * 0.35f : spec.rearGrip)) * surfGrip;
            float peak = spec.peakSlip * (1f + 0.7f * feel.loose), slide = Mathf.Lerp(spec.slideGrip, 0.95f, feel.loose);
            // Contact patch takes distance to develop side force, especially on gravel.
            // Release at a direction change so stale grip never pulls the car sideways.
            float slipTarget = Mathf.Atan2(vLat, Mathf.Max(Mathf.Abs(vLong), 0.5f)) * Mathf.Rad2Deg;
            if (lateralSlip[i] * slipTarget <= 0f) lateralSlip[i] = 0f;
            float relaxation = Mathf.Lerp(0.24f, 0.52f, Mathf.Clamp01(feel.loose));
            float response = 1f - Mathf.Exp(-dt * Mathf.Max(8f, Mathf.Abs(vLong)) / relaxation);
            lateralSlip[i] = Mathf.Lerp(lateralSlip[i], slipTarget, response);
            float slipDeg = Mathf.Abs(lateralSlip[i]);
            if (front) frontSlip = Mathf.Max(frontSlip, slipDeg * spec.peakSlip / peak);
            float curve = slipDeg < peak ? slipDeg / peak
                        : Mathf.Lerp(1f, slide, (slipDeg - peak) / 25f);
            float lat = -Mathf.Sign(vLat) * Mathf.Min(load * mu * curve, Mathf.Abs(vLat) * quarterMassPerStep * 0.5f);

            // Longitudinal: drive split front/rear, brakes, rolling + surface drag
            float share = front ? 1f - spec.rearDriveShare : spec.rearDriveShare;
            float lng = drive * spec.driveForce * 0.5f * share * power;
            float stopForce = Mathf.Abs(vLong) * quarterMassPerStep; // never brake past zero
            // Cap the combined resistance once so overlapping brakes cannot reverse a slow wheel.
            // Lift-off drag acts through the driven axle. Shift service braking
            // toward the front on grippy surfaces and relax the bias on gravel.
            float bias = Mathf.Lerp(0.58f, 0.52f, Mathf.Clamp01(feel.loose));
            float resistance = BrakeForce * 0.5f * brake * (front ? bias : 1f - bias)
                             + spec.driveForce * 0.5f * share * coast;
            if (handbrake && !front) resistance += HandbrakeForce * 0.5f;
            resistance += Mathf.Clamp01(Mathf.Abs(vLong)) * load * (feel.roll + water * 0.0025f * Mathf.Abs(vLong));
            lng -= Mathf.Sign(vLong) * Mathf.Min(resistance, stopForce);

            // Friction circle: drive + cornering share the same grip budget
            Vector2 f = new(lat, lng);
            float grip = load * mu;
            float asked = f.magnitude, over = asked > grip ? Mathf.Clamp01((asked - grip) / Mathf.Max(grip, 1f)) : 0f;
            if (asked > grip) f *= grip / asked;
            float slideSpeed = Mathf.Abs(vLat) * Mathf.InverseLerp(peak * 0.8f, peak * 2.2f, slipDeg);
            Contacts[i] = new Contact { on = true, kind = kind, water = water, point = hit.point, normal = hit.normal, slip = Mathf.Clamp01(Mathf.Max(over, slideSpeed / 6f) + (handbrake && !front && Speed > 4f ? 0.6f : 0f)) };
            bool locked = (handbrake && !front) || (brake > 0.5f && over > 0.3f);
            wheelspin[i] = Mathf.Lerp(wheelspin[i], locked ? -vLong * 0.9f : over * drive * 14f, 0.2f); // how much faster (or slower) the wheel turns than the road goes by
            // Sideways force acts just under centre-of-mass height: the body leans in corners but can't tip over (arcade trick).
            Vector3 latPoint = hit.point + up * (Vector3.Dot(rb.worldCenterOfMass - hit.point, up) * 0.8f);
            rb.AddForceAtPosition(side * f.x, latPoint);
            rb.AddForceAtPosition(fwd * f.y, hit.point);

            UpdateWheelVisual(i, hit.distance - spec.wheelRadius, front ? steerAngle : 0f, vLong + wheelspin[i], dt);
        }

        // Yaw stability: pull the spin rate back toward what the steering asks for. Strong with assists
        // (but still lets a handbrake drift hold up to ~45 deg), light without them so it never fully spins on its own.
        if (WheelsGrounded >= 3 && Speed > 3f)
        {
            float yaw = Vector3.Dot(rb.angularVelocity, up);
            float ideal = Speed * Mathf.Tan(steerAngle * Mathf.Deg2Rad) / (spec.frontAxle - spec.rearAxle);
            if (assists && driftMode)
            {
                // Drift assist: let the slide build to ~30 deg, then swing the nose back toward the travel direction.
                float excess = Mathf.Max(0f, Mathf.Abs(DriftAngle) - 30f) * Mathf.Sign(DriftAngle) * Mathf.Deg2Rad;
                rb.AddTorque(up * (excess * 30f - (Mathf.Abs(DriftAngle) > 30f ? yaw * 1.5f : 0f)) * rb.inertiaTensor.y);
            }
            else rb.AddTorque(-up * (yaw - ideal) * rb.inertiaTensor.y * (assists ? 4f : 0.8f));
        }

        // Aero drag + a little downforce
        Vector3 air = vel - Weather.Wind * 8f; // gusts push the car a little
        rb.AddForce(-air * air.magnitude * 0.35f);
        if (WheelsGrounded > 0) rb.AddForce(-up * Speed * Speed * 1.5f);

        // Auto-recover when flipped or fallen into the sea
        flippedTimer = (up.y < 0.3f && vel.magnitude < 3f) ? flippedTimer + dt : 0f;
        if (flippedTimer > 2f || transform.position.y < -5f) Respawn();
    }

    void OnCollisionEnter(Collision c)
    {
        float hit = c.impulse.magnitude / rb.mass; // speed change in m/s
        if (hit > 3f) Haptics.Buzz(hit > 8f ? 120 : 50);
    }

    void UpdateWheelVisual(int i, float drop, float steerDeg, float vLong, float dt)
    {
        Transform w = wheelVisuals[i];
        if (!w) return;
        spin[i] = (spin[i] + vLong / spec.wheelRadius * Mathf.Rad2Deg * dt) % 360f;
        w.localPosition = anchors[i] + Vector3.down * drop;
        w.localRotation = Quaternion.Euler(spin[i], steerDeg, 0f);
    }

    public void SetRespawn(Vector3 pos, Quaternion rot)
    {
        respawnPos = pos;
        respawnRot = rot;
    }

    public static readonly System.Collections.Generic.List<CarController> All = new();
    void OnEnable() => All.Add(this);
    void OnDisable() => All.Remove(this);

    public int Respawns { get; private set; }


    public void Respawn()
    {
        Respawns++;
        gearIndex = 0; Gear = 1; shiftLeft = 0f; EngineRev = 0.15f;
        System.Array.Clear(lastCompression, 0, lastCompression.Length);
        System.Array.Clear(wheelspin, 0, wheelspin.Length);
        System.Array.Clear(lateralSlip, 0, lateralSlip.Length);
        Debug.Log($"[respawn] {name} at {transform.position} up {transform.up.y:0.00} speed {Speed:0}");
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        Vector3 p = respawnPos + Vector3.up * 0.8f;
        rb.position = p;
        rb.rotation = respawnRot;
        transform.SetPositionAndRotation(p, respawnRot);
        flippedTimer = steer = frontSlip = 0f;
        driftMode = NitroActive = false;
        Speed = DriftAngle = 0f;
        WheelsGrounded = 0;
    }
}
