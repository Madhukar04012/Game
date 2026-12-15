using UnityEngine;

// Engine, tyre and wind sound for the player's car. The loops are generated in code, so there are no audio files.
public class CarAudio : MonoBehaviour
{
    const int Rate = 22050;
    static AudioClip engineClip, noiseClip;
    static readonly float[] GearTop = { 0.16f, 0.3f, 0.47f, 0.67f, 1f }; // share of top speed per gear

    public CarController car;
    AudioSource engine, tyres, wind;
    float rpm = 0.2f;

    void Start()
    {
        if (!engineClip) engineClip = MakeEngine();
        if (!noiseClip) noiseClip = MakeNoise();
        engine = Loop(engineClip);
        tyres = Loop(noiseClip);
        wind = Loop(noiseClip);
        wind.pitch = 0.5f;
    }

    void Update()
    {
        float speed = Mathf.Abs(car.Speed), share = Mathf.Clamp01(speed / car.spec.topSpeed);
        int g = 0;
        while (g < GearTop.Length - 1 && share > GearTop[g]) g++;
        float low = g == 0 ? 0f : GearTop[g - 1];
        float target = Mathf.Lerp(g == 0 ? 0.15f : 0.45f, 1f, (share - low) / (GearTop[g] - low));
        rpm = Mathf.MoveTowards(rpm, target, 2.5f * Time.deltaTime); // quick drop on a gear change
        engine.pitch = Mathf.Lerp(0.5f, 2.2f, rpm) * Mathf.Lerp(1.15f, 0.85f, Mathf.InverseLerp(900f, 1700f, car.spec.mass)); // heavy cars sound deeper
        engine.volume = 0.18f + 0.22f * car.throttleInput + (car.NitroActive ? 0.15f : 0f);

        float slide = car.WheelsGrounded >= 2 && speed > 5f ? Mathf.InverseLerp(8f, 35f, Mathf.Abs(car.DriftAngle)) : 0f;
        tyres.volume = Mathf.MoveTowards(tyres.volume, slide * 0.35f, 2f * Time.deltaTime);
        tyres.pitch = 1.1f + 0.3f * share;
        wind.volume = share * share * 0.25f;
    }

    AudioSource Loop(AudioClip clip)
    {
        var s = gameObject.AddComponent<AudioSource>();
        s.clip = clip; s.loop = true; s.spatialBlend = 0f; s.volume = 0f;
        s.Play();
        return s;
    }

    // One second of firing pulses: whole-number frequencies, so the loop has no click.
    static AudioClip MakeEngine()
    {
        var d = new float[Rate];
        for (int i = 0; i < Rate; i++)
        {
            float t = i / (float)Rate * Mathf.PI * 2f;
            float v = 0f;
            for (int h = 1; h <= 8; h++) v += Mathf.Sin(t * 70f * h + h * h * 0.7f) / h;
            v += 0.5f * Mathf.Sin(t * 35f);
            d[i] = (float)System.Math.Tanh(v * 1.2f) * 0.6f;
        }
        return Clip("Engine", d);
    }

    // Softened noise; the last part is cross-faded into the start so it loops cleanly.
    static AudioClip MakeNoise()
    {
        const int fade = 2000;
        var rng = new System.Random(7);
        var raw = new float[Rate + fade];
        float lp = 0f;
        for (int i = 0; i < raw.Length; i++) raw[i] = lp += ((float)rng.NextDouble() * 2f - 1f - lp) * 0.35f;
        var d = new float[Rate];
        for (int i = 0; i < Rate; i++) d[i] = i < fade ? Mathf.Lerp(raw[Rate + i], raw[i], i / (float)fade) : raw[i];
        return Clip("Noise", d);
    }

    static AudioClip Clip(string name, float[] data)
    {
        var c = AudioClip.Create(name, data.Length, 1, Rate, false);
        c.SetData(data, 0);
        return c;
    }
}
