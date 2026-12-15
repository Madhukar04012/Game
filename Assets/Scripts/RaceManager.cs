using UnityEngine;

public class Checkpoint : MonoBehaviour
{
    public int index;
    public RaceManager race;

    void OnTriggerEnter(Collider other)
    {
        if (race.IsPlayer(other)) race.HitCheckpoint(index);
    }
}

public class DriftZone : MonoBehaviour
{
    public RaceManager race;

    void OnTriggerEnter(Collider other)
    {
        if (race.IsPlayer(other)) race.EnterDrift();
    }

    void OnTriggerExit(Collider other)
    {
        if (race.IsPlayer(other)) race.EndDrift();
    }
}

// Free roam, plus two events: a checkpoint sprint (start by driving through the green gate)
// and a 60-second drift challenge (start by driving into the orange zone).
public class RaceManager : MonoBehaviour
{
    enum Mode { Free, Sprint, Drift }

    public CarController car;
    public Checkpoint[] checkpoints;
    public Renderer[][] gateRenderers;
    public System.Collections.Generic.List<Vector3> path; // the sprint route (rivals follow it)
    public const int Rivals = 3;

    readonly System.Collections.Generic.List<AIDriver> rivals = new();
    int playerIdx, finishedRivals;

    public bool IsPlayer(Collider c) => car && c.attachedRigidbody && c.attachedRigidbody.gameObject == car.gameObject;

    Mode mode;
    int next;
    float raceTime, bestTime;
    float driftLeft, driftScore, comboPoints, comboHold, noDriftTime, bestDrift;
    int comboMult = 1;
    string flash = "";
    float flashTime;

    public const float DriftDuration = 60f;
    public static bool SaveRecords = true; // off in the autotest, so its runs don't become the player's bests

    // Stores value if it beats the saved best (higher wins, or lower for times). True when it is a record.
    public static bool SaveBest(string key, float value, bool lowerWins = false)
    {
        float best = PlayerPrefs.GetFloat(key, 0f);
        if (best > 0f && (lowerWins ? value >= best : value <= best)) return false;
        if (SaveRecords) PlayerPrefs.SetFloat(key, value);
        return true;
    }

    public string Status => mode switch
    {
        Mode.Sprint => $"SPRINT  {Fmt(raceTime)}   POS {Place()}/{rivals.Count + 1}   CP {next}/{checkpoints.Length - 1}" + (bestTime > 0 ? $"\nBest {Fmt(bestTime)}" : ""),
        Mode.Drift => $"DRIFT  {driftScore:0}" + (comboPoints > 0 ? $"  +{comboPoints:0} x{comboMult}" : "") + $"\n{driftLeft:0}s left   Best {bestDrift:0}",
        _ => "Green gate = SPRINT   Orange zone = DRIFT\nHarbour ramp = JUMP   Blue gantry = SPEED TRAP",
    };

    public string Flash => flashTime > 0f ? flash : "";

    void Start()
    {
        bestTime = PlayerPrefs.GetFloat("bestSprint2", 0f) /* 2: the route changed with the big map */;
        bestDrift = PlayerPrefs.GetFloat("bestDrift", 0f);
        RefreshGates();
    }

    public void HitCheckpoint(int i)
    {
        if (mode == Mode.Drift) return;
        if (mode == Mode.Free)
        {
            if (i != 0) return;
            mode = Mode.Sprint; next = 1; raceTime = 0f;
            SpawnRivals();
            Show("SPRINT! GO GO GO");
        }
        else if (i == next)
        {
            Transform g = checkpoints[i].transform;
            car.SetRespawn(g.position, g.rotation);
            if (i == checkpoints.Length - 1)
            {
                bool record = SaveBest("bestSprint2", raceTime, true);
                if (record) bestTime = raceTime;
                int place = finishedRivals + 1;
                int prize = new[] { 3000, 2000, 1200, 600 }[Mathf.Min(place, 4) - 1];
                Garage.Earn(prize);
                Show($"FINISH {Ordinal(place)}  {Fmt(raceTime)}   +{prize} CR" + (record ? "\nNEW BEST!" : ""));
                LastPlace = place; LastTime = raceTime;
                mode = Mode.Free;
                Invoke(nameof(ClearRivals), 4f);
            }
            else
            {
                Show($"CHECKPOINT {i}/{checkpoints.Length - 1}");
                next++;
            }
        }
        RefreshGates();
    }

    public void EnterDrift()
    {
        if (mode != Mode.Free) return;
        mode = Mode.Drift;
        driftLeft = DriftDuration; driftScore = 0f; comboPoints = 0f; comboHold = 0f; comboMult = 1;
        Show("DRIFT ZONE! 60s");
    }

    public void EndDrift()
    {
        if (mode != Mode.Drift) return;
        BankCombo();
        mode = Mode.Free;
        bool record = driftScore > 0f && SaveBest("bestDrift", driftScore);
        if (record) bestDrift = driftScore;
        int prize = Mathf.Min(2000, (int)(driftScore / 10f));
        Garage.Earn(prize);
        Show($"DRIFT SCORE {driftScore:0}   +{prize} CR" + (record ? "\nNEW BEST!" : ""));
    }

    void Update()
    {
        float dt = Time.deltaTime;
        flashTime -= dt;

        if (mode == Mode.Sprint)
        {
            raceTime += dt;
            playerIdx = AIDriver.Advance(path, playerIdx, car.transform.position);
            finishedRivals = 0;
            foreach (var r in rivals) if (r.Finished) finishedRivals++;
        }
        if (mode != Mode.Drift) return;

        driftLeft -= dt;
        float angle = Mathf.Abs(car.DriftAngle);
        bool drifting = car.Speed > 7f && angle > 12f && angle < 100f && car.WheelsGrounded >= 2;
        if (drifting)
        {
            noDriftTime = 0f;
            comboHold += dt;
            comboMult = Mathf.Min(5, 1 + (int)(comboHold / 2f)); // +1 multiplier per 2s held
            comboPoints += dt * car.SpeedKmh * Mathf.Min(angle, 60f) / 10f;
        }
        else if ((noDriftTime += dt) > 1f) BankCombo();

        if (driftLeft <= 0f) EndDrift();
    }

    void BankCombo()
    {
        if (comboMult >= 3) Haptics.Buzz(80); // "perfect drift" buzz
        driftScore += comboPoints * comboMult;
        comboPoints = 0f; comboHold = 0f; comboMult = 1;
    }

    // Free roam shows only the green start gate; in a sprint only the next gate is shown, in yellow.
    void RefreshGates()
    {
        for (int i = 0; i < checkpoints.Length; i++)
        {
            bool show = mode == Mode.Sprint ? i == next : i == 0;
            Color c = mode == Mode.Sprint ? (i == checkpoints.Length - 1 ? Color.white : new Color(1f, 0.85f, 0.1f)) : new Color(0.2f, 0.9f, 0.3f);
            foreach (Renderer r in gateRenderers[i])
            {
                r.enabled = show;
                r.material.SetColor("_BaseColor", c);
            }
        }
    }

    public int LastPlace { get; private set; }
    public float LastTime { get; private set; }

    // Three rivals from the player's class, starting a few metres ahead at the player's speed.
    void SpawnRivals()
    {
        ClearRivals();
        CancelInvoke(nameof(ClearRivals));
        playerIdx = AIDriver.Advance(path, 0, car.transform.position);
        var pool = new System.Collections.Generic.List<CarSpec>();
        foreach (var s in World.I.specs) if (s.carClass == car.spec.carClass && s.name != car.spec.name) pool.Add(s);
        if (pool.Count == 0) pool.AddRange(World.I.specs);
        float[] lanes = { -4.5f, 4.5f, 0f };
        float[] ahead = { 12f, 12f, 24f };
        Vector3 dir = (path[playerIdx + 1] - path[playerIdx]).normalized;
        Vector3 right = Vector3.Cross(Vector3.up, dir).normalized;
        float along = Vector3.Dot(car.transform.position - path[playerIdx], dir);
        for (int i = 0; i < Rivals; i++)
        {
            var spec = pool[Random.Range(0, pool.Count)];
            Vector3 pos = path[playerIdx] + dir * (along + ahead[i]) + right * lanes[i] + Vector3.up * 0.6f;
            var rc = World.I.SpawnRival(spec, pos, Quaternion.LookRotation(new Vector3(dir.x, 0f, dir.z)));
            rc.GetComponent<Rigidbody>().linearVelocity = dir * Mathf.Max(car.Speed, 8f);
            var ai = rc.gameObject.AddComponent<AIDriver>();
            ai.car = rc; ai.path = path; ai.lane = lanes[i] * 0.5f; ai.rival = car;
            ai.skill = 0.93f + 0.04f * i;
            rivals.Add(ai);
        }
    }

    void ClearRivals()
    {
        foreach (var r in rivals) if (r) Destroy(r.gameObject);
        rivals.Clear();
        finishedRivals = 0;
    }

    int Place()
    {
        float me = AIDriver.Progress01(path, playerIdx, car.transform.position);
        int place = 1;
        foreach (var r in rivals) if (r.Progress > me) place++;
        return place;
    }

    static string Ordinal(int n) => n + (n == 1 ? "st" : n == 2 ? "nd" : n == 3 ? "rd" : "th");

    public void Show(string msg) { flash = msg; flashTime = 2.5f; }

    static string Fmt(float t) => $"{(int)(t / 60f)}:{t % 60f:00.00}";
}
