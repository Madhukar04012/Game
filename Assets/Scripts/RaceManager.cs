using UnityEngine;

public class Checkpoint : MonoBehaviour
{
    public int index;
    public RaceManager race;

    void OnTriggerEnter(Collider other)
    {
        if (other.attachedRigidbody && other.attachedRigidbody.GetComponent<CarController>()) race.HitCheckpoint(index);
    }
}

public class DriftZone : MonoBehaviour
{
    public RaceManager race;

    void OnTriggerEnter(Collider other)
    {
        if (other.attachedRigidbody && other.attachedRigidbody.GetComponent<CarController>()) race.EnterDrift();
    }

    void OnTriggerExit(Collider other)
    {
        if (other.attachedRigidbody && other.attachedRigidbody.GetComponent<CarController>()) race.EndDrift();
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

    Mode mode;
    int next;
    float raceTime, bestTime;
    float driftLeft, driftScore, comboPoints, comboHold, noDriftTime, bestDrift;
    int comboMult = 1;
    string flash = "";
    float flashTime;

    public const float DriftDuration = 60f;

    public string Status => mode switch
    {
        Mode.Sprint => $"SPRINT  {Fmt(raceTime)}   CP {next}/{checkpoints.Length - 1}" + (bestTime > 0 ? $"\nBest {Fmt(bestTime)}" : ""),
        Mode.Drift => $"DRIFT  {driftScore:0}" + (comboPoints > 0 ? $"  +{comboPoints:0} x{comboMult}" : "") + $"\n{driftLeft:0}s left   Best {bestDrift:0}",
        _ => "Green gate = SPRINT   Orange zone = DRIFT",
    };

    public string Flash => flashTime > 0f ? flash : "";

    void Start()
    {
        bestTime = PlayerPrefs.GetFloat("bestSprint", 0f);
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
            Show("SPRINT! GO GO GO");
        }
        else if (i == next)
        {
            Transform g = checkpoints[i].transform;
            car.SetRespawn(g.position, g.rotation);
            if (i == checkpoints.Length - 1)
            {
                bool record = bestTime <= 0f || raceTime < bestTime;
                if (record) { bestTime = raceTime; PlayerPrefs.SetFloat("bestSprint", bestTime); }
                Show($"FINISH  {Fmt(raceTime)}" + (record ? "\nNEW BEST!" : ""));
                mode = Mode.Free;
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
        bool record = driftScore > bestDrift;
        if (record) { bestDrift = driftScore; PlayerPrefs.SetFloat("bestDrift", bestDrift); }
        Show($"DRIFT SCORE {driftScore:0}" + (record ? "\nNEW BEST!" : ""));
    }

    void Update()
    {
        float dt = Time.deltaTime;
        flashTime -= dt;

        if (mode == Mode.Sprint) raceTime += dt;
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

    void Show(string msg) { flash = msg; flashTime = 2.5f; }

    static string Fmt(float t) => $"{(int)(t / 60f)}:{t % 60f:00.00}";
}
