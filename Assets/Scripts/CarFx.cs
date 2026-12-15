using UnityEngine;

// What the tyres do to the world: spray on wet roads, splashes in puddles, dust from sand and dirt, snow powder,
// smoke when sliding on tarmac, and the marks they leave behind. Reads the contact info from CarController.
public class CarFx : MonoBehaviour
{
    public CarController car;
    ParticleSystem puff; readonly TrailRenderer[] marks = new TrailRenderer[4]; readonly Color[] markColor = new Color[4]; readonly float[] owed = new float[4];
    static Material puffMat, markMat;
    int respawns;

    void Start()
    {
        if (!puffMat) { puffMat = Resources.Load<Material>("SteamMat"); markMat = new Material(puffMat) { mainTexture = Texture2D.whiteTexture, renderQueue = 2460 }; }
        puff = Weather.Particles("Puffs", puffMat, 160); puff.transform.SetParent(transform, false);
        var main = puff.main; main.gravityModifier = 0.12f; Weather.Fade(puff);
        var grow = puff.sizeOverLifetime; grow.enabled = true; grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.35f, 1f, 1.6f));
        puff.Play();
        for (int i = 0; i < 4; i++)
        {
            var t = new GameObject("Mark").AddComponent<TrailRenderer>(); t.transform.SetParent(transform, false); marks[i] = t;
            t.sharedMaterial = markMat; t.time = 9f; t.minVertexDistance = 0.35f; t.widthMultiplier = 0.2f; t.alignment = LineAlignment.TransformZ; t.emitting = false;
            t.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; t.receiveShadows = false;
        }
    }

    void LateUpdate()
    {
        if (respawns != car.Respawns) { respawns = car.Respawns; foreach (var t in marks) { t.emitting = false; t.Clear(); } return; }
        float speed = car.Velocity.magnitude; var p = new ParticleSystem.EmitParams();
        for (int i = 0; i < 4; i++)
        {
            var c = car.Contacts[i]; var trail = marks[i];
            if (!c.on) { trail.emitting = false; continue; }
            bool loose = c.kind is Ground.Sand or Ground.Snow or Ground.Soil or Ground.Dirt, road = c.kind == Ground.Asphalt; float wet = Weather.Wet;

            // Marks: black rubber when sliding on tarmac, ruts in loose ground
            bool mark = speed > 1.5f && (road ? c.slip > 0.35f && wet < 0.4f : loose);
            if (mark)
            {
                Color k = c.kind switch { Ground.Sand => new Color(0.3f, 0.24f, 0.16f, 0.35f), Ground.Snow => new Color(0.55f, 0.62f, 0.72f, 0.5f), Ground.Asphalt => new Color(0.02f, 0.02f, 0.02f, 0.5f), _ => new Color(0.14f, 0.1f, 0.06f, 0.4f) };
                if (k != markColor[i]) { markColor[i] = k; trail.emitting = false; trail.Clear(); trail.startColor = k; trail.endColor = new Color(k.r, k.g, k.b, 0f); }
                trail.transform.SetPositionAndRotation(c.point + c.normal * 0.035f, Quaternion.LookRotation(-c.normal, car.transform.forward));
            }
            trail.emitting = mark;

            // Puffs, mostly from the rear wheels
            float rate = 0f, size = 0.9f, life = 0.7f, rise = 0.8f; Color col = Color.white;
            if (road && c.water > 0.25f && speed > 5f) { rate = speed * 2.2f; col = new Color(0.8f, 0.86f, 0.92f, 0.4f); size = 1.1f; rise = 2.2f; }        // through a puddle
            else if (road && wet > 0.3f && speed > 9f) { rate = speed * 0.8f * wet; col = new Color(0.78f, 0.83f, 0.88f, 0.16f); size = 1.5f; life = 0.9f; } // road spray
            else if (road && c.slip > 0.5f && speed > 4f) { rate = 16f; col = new Color(0.85f, 0.85f, 0.85f, 0.16f); size = 1.3f; life = 1.2f; }            // tyre smoke
            else if (loose && speed > 3f)
            {
                rate = (speed * 0.5f + c.slip * 12f) * (c.kind == Ground.Snow ? 1f : 1f - 0.85f * wet); size = 1.2f; life = 1.1f;
                col = c.kind switch { Ground.Snow => new Color(0.95f, 0.97f, 1f, 0.42f), Ground.Sand => new Color(0.83f, 0.74f, 0.58f, 0.3f), _ => new Color(0.5f, 0.42f, 0.32f, 0.3f) };
            }
            else if (c.kind == Ground.Grass && c.slip > 0.4f) { rate = 8f; col = new Color(0.3f, 0.34f, 0.18f, 0.3f); size = 0.5f; life = 0.5f; }
            owed[i] = Mathf.Min(owed[i] + rate * (i < 2 ? 0.35f : 1f) * Time.deltaTime, 4f);
            Color light = RenderSettings.ambientSkyColor + RenderSettings.sun.color * (RenderSettings.sun.intensity * 0.6f); light.a = 1f; col *= light; // unlit puffs: follow the daylight
            for (; owed[i] >= 1f; owed[i] -= 1f)
            {
                p.position = c.point + Vector3.up * 0.15f + Random.insideUnitSphere * 0.15f; p.velocity = car.Velocity * 0.35f + Weather.Wind * 2f + new Vector3(Random.Range(-0.8f, 0.8f), rise * Random.Range(0.5f, 1.2f), Random.Range(-0.8f, 0.8f));
                p.startSize = size * Random.Range(0.6f, 1.2f); p.startLifetime = life * Random.Range(0.7f, 1.2f); p.startColor = col; p.rotation = Random.Range(0f, 360f); puff.Emit(p, 1);
            }
        }
    }
}
