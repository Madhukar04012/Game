using System.Collections.Generic;
using UnityEngine;

// Ambient cars cruising the highways both ways near the player. Cars that fall too far behind or
// reach the end are moved to a fresh spot 150-350 m from the player. Count is set per tier.
public class Traffic : MonoBehaviour
{
    public Transform player;
    int count;
    readonly List<AIDriver> cars = new();
    readonly List<(List<Vector3> there, List<Vector3> back)> roads = new();
    CarSpec[] pool;
    CarSpec coming; // the next car, loading in the background

    public void SetCount(int n) => count = n;

    void Start()
    {
        foreach (var r in Level.Roads)
        {
            if (r.dirt) continue;
            var back = new List<Vector3>(r.coarse); back.Reverse(); roads.Add((r.coarse, back));
        }
        var list = new List<CarSpec>();
        foreach (var s in World.I.specs)
            if (s.carClass.StartsWith("D") || s.carClass == "Fun" || s.carClass.StartsWith("C")) list.Add(s);
        pool = list.Count > 0 ? list.ToArray() : World.I.specs;
    }

    void Update()
    {
        if (!player) return;
        while (cars.Count > count) { Destroy(cars[^1].gameObject); cars.RemoveAt(cars.Count - 1); }
        if (cars.Count < count && Time.frameCount % 10 == 0) // one new car every few frames, not all at once
        {
            if (!coming) { coming = pool[Random.Range(0, pool.Length)]; coming.Preload(); }
            else if (coming.Ready && Place(out var pos, out var rot, out var dirPath, out int idx))
            {
                var c = World.I.SpawnRival(coming, pos, rot);
                coming.Release(); coming = null;
                c.gameObject.name = "Traffic " + c.gameObject.name;
                var ai = c.gameObject.AddComponent<AIDriver>();
                ai.car = c; ai.path = dirPath; ai.Index = idx; ai.lane = 4.5f; ai.cautious = true;
                ai.maxSpeed = Random.Range(18f, 26f);
                c.GetComponent<Rigidbody>().linearVelocity = rot * Vector3.forward * ai.maxSpeed * 0.8f;
                cars.Add(ai);
            }
        }
        // Recycle cars that are far away or done (one per frame)
        for (int i = 0; i < cars.Count; i++)
        {
            var ai = cars[i];
            if (ai && !ai.Finished && ai.car.Respawns == 0 /* got stuck: resetting it on the spot would stack it on the next stuck car */ && (ai.transform.position - player.position).sqrMagnitude < 450f * 450f) continue;
            if (ai) Destroy(ai.gameObject);
            cars.RemoveAt(i);
            break;
        }
    }

    // A random point on the highway 150-350 m from the player, out of sight distance-wise, either direction.
    bool Place(out Vector3 pos, out Quaternion rot, out List<Vector3> dirPath, out int idx)
    {
        pos = default; rot = default; dirPath = null; idx = 0;
        for (int tries = 0; tries < 60; tries++)
        {
            var (there, back) = roads[Random.Range(0, roads.Count)];
            dirPath = Random.value < 0.5f ? back : there;
            idx = Random.Range(1, dirPath.Count - 4);
            float d = Vector3.Distance(dirPath[idx], player.position);
            if (d < 150f || d > 350f) continue;
            Vector3 dir = dirPath[idx + 1] - dirPath[idx];
            Vector3 flat = new Vector3(dir.x, 0f, dir.z).normalized;
            pos = dirPath[idx] + Vector3.Cross(Vector3.up, flat) * 4.5f + Vector3.up * 0.6f;
            if (CarNear(pos)) continue;
            rot = Quaternion.LookRotation(flat);
            return true;
        }
        return false;
    }

    public int Count => cars.Count;

    static bool CarNear(Vector3 p)
    {
        foreach (var c in Physics.OverlapSphere(p + Vector3.up, 6f, ~0, QueryTriggerInteraction.Ignore))
            if (c.attachedRigidbody) return true;
        return false;
    }
}
