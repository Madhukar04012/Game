using System.Collections.Generic;
using UnityEngine;

// Drives a CarController along a path: steers toward a point ahead (pure pursuit), slows for bends
// it can see coming, and rubber-bands a little toward the player so races stay close.
public class AIDriver : MonoBehaviour
{
    public CarController car;
    public List<Vector3> path;
    public float lane;            // metres right of the path centre
    public float skill = 1f;      // ~0.9 .. 1.05
    public CarController rival;   // the player, for rubber-banding (null = none)
    public float maxSpeed = 999f; // m/s cap (traffic cruises)
    public bool cautious;         // traffic: brake for any car ahead

    public int Index { get; set; } // set when spawning mid-route
    float stuck;
    public bool Finished => Index >= path.Count - 1 || Progress > path.Count - 1.9f; // just past the finish gate (sample Count - 2)
    public float Progress => Progress01(path, Index, car.transform.position);

    void FixedUpdate()
    {
        if (!car) return;
        if (Finished)
        {
            // Holding the service brake below 1 m/s engages reverse.
            car.throttleInput = 0f;
            car.brakeInput = car.Speed > 1.2f ? 1f : 0f;
            car.nitroInput = false;
            car.handbrake = car.Speed <= 1.2f;
            return;
        }
        Vector3 p = car.transform.position;
        int before = Index;
        Index = Advance(path, Index, p);
        if (Index != before && Index < path.Count - 1) // respawn on the road here, facing along it
        {
            Vector3 d = path[Index + 1] - path[Index];
            car.SetRespawn(path[Index] + Vector3.Cross(Vector3.up, d.normalized) * lane, Quaternion.LookRotation(new Vector3(d.x, 0f, d.z)));
        }
        stuck = car.Speed < 2f && car.throttleInput > 0f ? stuck + Time.fixedDeltaTime : 0f;
        if (stuck > 4f) { stuck = 0f; car.Respawn(); }

        float v = car.Speed;
        Vector3 target = PointAhead(Index, 7f + v * 0.55f, p);
        Vector3 local = car.transform.InverseTransformPoint(target);
        float want = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
        float maxAngle = 32f / (1f + Mathf.Abs(v) / 8f); // same formula as CarController
        car.steerInput = Mathf.Clamp(want / maxAngle, -1f, 1f);

        // Brake for the sharpest bend in the next few seconds of road
        float bend = BendAhead(Index, 25f + v * 2.2f);
        float vTarget = Mathf.Lerp(car.spec.topSpeed, 17f, Mathf.Clamp01(bend / 75f)) * skill;

        // Rubber band: up to ±8% depending on the gap to the player
        if (rival)
        {
            float gap = Progress - Progress01(path, Advance(path, Mathf.Max(0, Index - 15), rival.transform.position), rival.transform.position);
            vTarget *= 1f - Mathf.Clamp(gap * 0.004f, -0.08f, 0.08f); // gap in path samples (~20 m each)
            car.nitroInput = gap < -4f && bend < 20f;
        }

        vTarget = Mathf.Min(vTarget, maxSpeed);
        if (!cautious)
        {
            vTarget = Mathf.Min(vTarget, CornerLimit(v));
            if (v >= vTarget - 2f) car.nitroInput = false;
        }
        if (cautious && Physics.SphereCast(p + Vector3.up * 0.7f + car.transform.forward * 2.6f, 1f, car.transform.forward, out RaycastHit h, 4f + v * 1.3f, ~0, QueryTriggerInteraction.Ignore)
            && h.rigidbody && h.rigidbody != car.GetComponent<Rigidbody>())
            vTarget = Mathf.Min(vTarget, h.distance < 5f ? 0f : h.rigidbody.linearVelocity.magnitude * 0.8f);

        car.throttleInput = v < vTarget ? (cautious ? 0.6f : 1f) : 0f;
        car.brakeInput = v > vTarget + 3f ? Mathf.Clamp01((v - vTarget) / 8f) : 0f;
        car.handbrake = false;
    }

    // Moves idx forward while the next sample is closer to p.
    public static int Advance(List<Vector3> path, int idx, Vector3 p)
    {
        idx = Mathf.Clamp(idx, 0, path.Count - 1);
        while (idx < path.Count - 1 && (path[idx + 1] - p).sqrMagnitude < (path[idx] - p).sqrMagnitude) idx++;
        return idx;
    }

    // Path index plus the fraction to the next sample, for comparing positions.
    public static float Progress01(List<Vector3> path, int idx, Vector3 p)
    {
        if (idx >= path.Count - 1) return idx;
        Vector3 seg = path[idx + 1] - path[idx];
        return idx + Mathf.Clamp01(Vector3.Dot(p - path[idx], seg) / seg.sqrMagnitude);
    }

    Vector3 PointAhead(int idx, float dist, Vector3 p)
    {
        Vector3 from = p;
        for (int i = idx + 1; i < path.Count; i++)
        {
            float d = Vector3.Distance(from, path[i]);
            if (d >= dist || i == path.Count - 1)
            {
                Vector3 pt = Vector3.Lerp(from, path[i], Mathf.Min(1f, dist / Mathf.Max(d, 0.01f)));
                Vector3 dir = path[Mathf.Min(i, path.Count - 1)] - path[i - 1];
                return pt + Vector3.Cross(Vector3.up, dir.normalized) * lane;
            }
            dist -= d; from = path[i];
        }
        return path[path.Count - 1];
    }

    // Look beyond the steering target. Estimate the speed a bend supports from its
    // radius, then allow for the distance still available to brake before entry.
    float CornerLimit(float speed)
    {
        float grip = Mathf.Lerp(1f, 0.79f, Weather.Wet);
        float distance = 0f, limitSquared = float.PositiveInfinity;
        float horizon = 45f + speed * speed / (13f * grip);
        for (int i = Mathf.Max(1,Index); i < path.Count-1 && distance < horizon; i++)
        {
            var incoming = path[i]-path[i-1];
            var outgoing = path[i+1]-path[i];
            incoming.y = outgoing.y = 0;
            float curvature = (incoming.normalized-outgoing.normalized).magnitude /
                              Mathf.Max(1f,0.5f*(incoming.magnitude+outgoing.magnitude));
            if (curvature > 0.0001f)
            {
                float cornerSquared = 8f * grip / curvature;
                float braking = 13f * grip * Mathf.Max(0f,distance-12f);
                limitSquared = Mathf.Min(limitSquared,cornerSquared+braking);
            }
            distance += outgoing.magnitude;
        }
        return Mathf.Max(14f,Mathf.Sqrt(limitSquared));
    }

    float BendAhead(int idx, float dist)
    {
        if (idx >= path.Count - 2) return 0f;
        Vector3 d0 = path[idx + 1] - path[idx];
        float max = 0f, run = 0f;
        for (int i = idx + 1; i < path.Count - 1 && run < dist; i++)
        {
            Vector3 d = path[i + 1] - path[i];
            run += d.magnitude;
            max = Mathf.Max(max, Vector3.Angle(new Vector3(d0.x, 0, d0.z), new Vector3(d.x, 0, d.z)));
        }
        return max;
    }
}
