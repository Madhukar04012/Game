using UnityEngine;

// Two always-on skill events: the danger jump (ramp at the harbour, scored by distance)
// and the speed trap (blue gantry on the east highway, scored by speed). 1-3 stars each.
public class SkillEvents : MonoBehaviour
{
    public RaceManager race;
    public float LastJump { get; private set; }   // metres
    public float LastTrap { get; private set; }   // km/h

    static readonly float[] JumpStars = { 40f, 80f, 130f }, TrapStars = { 120f, 180f, 240f };

    Vector3 trapPos, trapDir, takeoff, last;
    bool onRamp, flying;
    int respawns;
    CarController tracked;

    void Start()
    {
        trapPos = Level.HighwayPath[Level.TrapIndex];
        trapDir = (Level.HighwayPath[Level.TrapIndex + 1] - trapPos).normalized;
    }

    void FixedUpdate()
    {
        var car = race.car;
        if (!car) return;
        Vector3 p = car.transform.position;
        if (car != tracked || car.Respawns != respawns) // new car or teleport: forget the attempt
        {
            tracked = car; respawns = car.Respawns; last = p; onRamp = flying = false;
            return;
        }

        // Speed trap: crossed the gantry line, either way, between the posts
        float before = Vector3.Dot(last - trapPos, trapDir), now = Vector3.Dot(p - trapPos, trapDir);
        if (before * now < 0f && (p - trapPos).sqrMagnitude < 11f * 11f)
        {
            LastTrap = Mathf.Abs(car.SpeedKmh);
            Report("SPEED TRAP", "bestTrap", LastTrap, "km/h", TrapStars);
        }
        last = p;

        // Danger jump: all wheels leave the ramp, then at least two touch down
        Vector3 r = p - Level.RampBase;
        bool over = r.x > 0f && r.x < Level.RampLength + 3f && Mathf.Abs(r.z) < 5f;
        if (over && car.WheelsGrounded >= 2) { onRamp = true; takeoff = p; flying = false; }
        else if (onRamp && car.WheelsGrounded == 0) { onRamp = false; flying = true; }
        else if (!over) onRamp = false;
        if (flying && car.WheelsGrounded >= 2)
        {
            flying = false;
            LastJump = Vector3.ProjectOnPlane(p - takeoff, Vector3.up).magnitude;
            if (LastJump > 8f) Report("DANGER JUMP", "bestJump", LastJump, "m", JumpStars);
        }
    }

    void Report(string title, string key, float value, string unit, float[] stars)
    {
        int n = 0;
        foreach (float s in stars) if (value >= s) n++;
        bool record = RaceManager.SaveBest(key, value);
        int prize = record ? n * 300 : 0; // only for a new best, so it can't be farmed
        Garage.Earn(prize);
        race.Show($"{title}  {value:0} {unit}   {n}/3 STARS" + (record ? $"\nNEW BEST!  +{prize} CR" : ""));
    }
}
