using System.Collections.Generic;
using UnityEngine;

// Draws the things the baker placed (Level.Spots): houses, farms, offices, sheep, hay, hot pools, signs, boats, beach
// umbrellas, the lighthouse. Everything in a 256 m square becomes one mesh, so a whole village is a few draw calls.
public static class Places
{
    static System.Func<Color, Material> mat;
    static Material white, dark, wood, steel, glow, concrete, green;
    static Material[] fronts;
    static System.Random rng;
    static float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

    static readonly Color[] Walls = { new(0.93f, 0.92f, 0.88f), new(0.86f, 0.83f, 0.74f), new(0.72f, 0.79f, 0.8f), new(0.8f, 0.72f, 0.6f), new(0.62f, 0.7f, 0.62f) };
    static readonly Color[] Roofs = { new(0.5f, 0.14f, 0.11f), new(0.17f, 0.28f, 0.22f), new(0.24f, 0.26f, 0.29f), new(0.45f, 0.47f, 0.48f), new(0.2f, 0.27f, 0.36f) };
    static readonly Color[] Cloth = { new(0.95f, 0.3f, 0.2f), new(0.1f, 0.6f, 0.75f), new(1f, 0.8f, 0.2f), new(0.95f, 0.95f, 0.95f), new(0.95f, 0.5f, 0.6f) };

    public static void Build(Transform root, System.Func<Color, Material> m, Material glowMat, Material[] facades)
    {
        mat = m; glow = glowMat; fronts = facades; concrete = Resources.Load<Material>("ConcreteMat");
        white = mat(new Color(0.93f, 0.93f, 0.92f)); dark = mat(new Color(0.13f, 0.13f, 0.14f)); wood = mat(new Color(0.46f, 0.33f, 0.22f)); steel = mat(new Color(0.62f, 0.64f, 0.66f)); green = mat(new Color(0.02f, 0.3f, 0.16f));
        var big = new Dictionary<Vector2Int, MeshBuilder>(); var small = new Dictionary<Vector2Int, MeshBuilder>(); // small things are hidden beyond the Props distance
        MeshBuilder In(Dictionary<Vector2Int, MeshBuilder> d, Vector3 p) { var k = new Vector2Int(Mathf.FloorToInt(p.x / 256f), Mathf.FloorToInt(p.z / 256f)); if (!d.TryGetValue(k, out var b)) d[k] = b = new MeshBuilder(); return b; }
        foreach (var s in Level.Spots)
        {
            rng = new System.Random((int)(s.pos.x * 13f) ^ (int)(s.pos.z * 7919f)); Quaternion q = Quaternion.Euler(0f, s.yaw, 0f); Vector3 p = s.pos;
            if (s.kind.StartsWith("sign")) { Sign(root, In(small, p), p, q, s.kind[4..]); continue; }
            switch (s.kind)
            {
                case "house": House(In(big, p), p, q, false); break;
                case "chalet": House(In(big, p), p, q, true); break;
                case "barn": Barn(In(big, p), p, q); break;
                case "office": Office(In(big, p), p, q); break;
                case "sheep": Sheep(In(small, p), p); break;
                case "hay": for (int i = 0; i < 5; i++) { Vector3 at = Ground(p + new Vector3(R(-16f, 16f), 0f, R(-16f, 16f))); In(small, p).Cylinder(at + Vector3.down * 0.1f, 0.85f, 0.85f, 1.35f, 10, mat(i % 3 == 0 ? new Color(0.75f, 0.85f, 0.78f) : new Color(0.72f, 0.6f, 0.32f)), true); } break;
                case "boat": Landmarks.Boat(In(big, p), p, s.yaw, rng.Next(3) > 0, R(0.9f, 1.5f)); break;
                case "umbrella": Umbrella(In(small, p), p, q); break;
                case "lighthouse": Landmarks.Lighthouse(root, p); break;
                case "pool1": case "pool2": case "steam": Pool(root, In(small, p), p, s.kind); break;
            }
        }
        foreach (var kv in big) kv.Value.Build("Places", root);
        foreach (var kv in small) { var go = kv.Value.Build("Small places", root); if (go) go.layer = Landmarks.PropsLayer; }
    }

    static Vector3 Ground(Vector3 p) { p.y = Island.GroundY(p); return p; }

    // NZ villa or bungalow: weatherboard walls, coloured iron roof, veranda, chimney. Chalet: dark timber and stone, steeper roof.
    static void House(MeshBuilder mb, Vector3 p, Quaternion q, bool chalet)
    {
        float w = R(10f, 14f), d = R(7.5f, 9f), h = chalet ? R(4.6f, 6f) : 3.1f, rise = chalet ? d * 0.62f : d * 0.3f;
        p.y = Mathf.Max(p.y, Mathf.Max(Island.GroundY(p + q * new Vector3(w * 0.4f, 0f, d * 0.4f)), Island.GroundY(p - q * new Vector3(w * 0.4f, 0f, d * 0.4f))) - 0.3f);
        Material wall = chalet ? mat(new Color(0.34f, 0.23f, 0.15f)) : mat(Walls[rng.Next(Walls.Length)]), roof = mat(Roofs[chalet ? 2 + rng.Next(2) : rng.Next(Roofs.Length)]), pane = rng.Next(3) == 0 ? glow : dark;
        mb.Box(p + Vector3.down * 1.3f, new Vector3(w + 0.4f, 3.4f, d + 0.4f), q, concrete, true);
        mb.Box(p + q * new Vector3(0f, 0.4f + h * 0.5f, 0f), new Vector3(w, h, d), q, wall, true);
        mb.Gable(p + q * new Vector3(0f, 0.4f + h, 0f), new Vector3(w + 1f, rise, d + 1.4f), q, roof, wall);
        for (int floor = 0; floor < (h > 4f ? 2 : 1); floor++)
            foreach (float side in new[] { -1f, 1f })
                for (int i = 0; i < 3; i++)
                {
                    var at = new Vector3((i - 1) * w * 0.3f, 1.95f + floor * 2.4f, side * (d * 0.5f + 0.03f)); bool door = side > 0f && i == 1 && floor == 0;
                    mb.Box(p + q * (door ? at + Vector3.down * 0.45f : at), door ? new Vector3(1.3f, 2.3f, 0.12f) : new Vector3(1.9f, 1.5f, 0.1f), q, white);
                    mb.Box(p + q * ((door ? at + Vector3.down * 0.45f : at) + Vector3.forward * side * 0.05f), door ? new Vector3(0.95f, 2f, 0.1f) : new Vector3(1.6f, 1.2f, 0.08f), q, door ? roof : pane);
                }
        // Gutter, ridge cap and veranda rails. Keep an open path to the door.
        mb.Box(p + q * new Vector3(0, h + rise + 0.43f, 0), new Vector3(w + 1.1f, 0.11f, 0.19f), q, roof);
        foreach (float side in new[] { -1f, 1f })
        {
            mb.Box(p + q * new Vector3(0, h + 0.38f, side * (d * 0.5f + 0.7f)),
                new Vector3(w + 1.05f, 0.13f, 0.15f), q, steel);
            mb.Box(p + q * new Vector3(side * (w / 3f - 0.15f), 1.27f, d * 0.5f + 2.3f),
                new Vector3((w - 0.5f) / 3f, 0.1f, 0.12f), q, chalet ? wood : white);
        }
        // veranda along the front
        mb.Box(p + q * new Vector3(0f, 0.3f, d * 0.5f + 1.2f), new Vector3(w, 0.25f, 2.4f), q, wood); mb.Box(p + q * new Vector3(0f, 3.15f, d * 0.5f + 1.3f), new Vector3(w + 0.6f, 0.12f, 2.8f), q * Quaternion.Euler(8f, 0f, 0f), roof);
        for (int i = 0; i < 4; i++) mb.Box(p + q * new Vector3((i / 3f - 0.5f) * (w - 0.5f), 1.7f, d * 0.5f + 2.3f), new Vector3(0.14f, 2.7f, 0.14f), q, white);
        mb.Box(p + q * new Vector3(w * 0.28f, h + rise, -d * 0.12f), new Vector3(0.8f, 2f, 0.8f), q, chalet ? concrete : mat(new Color(0.5f, 0.28f, 0.2f)));
    }

    static void Barn(MeshBuilder mb, Vector3 p, Quaternion q)
    {
        Material red = mat(new Color(0.46f, 0.13f, 0.1f)), roof = mat(Roofs[3]);
        mb.Box(p + q * new Vector3(0f, 2.2f, 0f), new Vector3(18f, 5.4f, 11f), q, red, true); mb.Gable(p + q * new Vector3(0f, 4.9f, 0f), new Vector3(19f, 3.2f, 12.4f), q, roof, red);
        mb.Box(p + q * new Vector3(-3f, 2.1f, 5.55f), new Vector3(4.4f, 4f, 0.1f), q, dark); mb.Box(p + q * new Vector3(5f, 2.4f, 5.55f), new Vector3(1.6f, 1.2f, 0.1f), q, white);
        mb.Cylinder(Ground(p + q * new Vector3(14f, 0f, -2f)) + Vector3.down * 0.5f, 2.2f, 2.2f, 8f, 12, steel, true);
    }

    static void Office(MeshBuilder mb, Vector3 p, Quaternion q)
    {
        float w = R(17f, 22f), d = R(16f, 21f), h = 4f * rng.Next(3, 12); var front = fronts[rng.Next(fronts.Length - 1)];
        mb.Box(p + Vector3.down * 1.5f, new Vector3(w + 4f, 3.3f, d + 4f), q, concrete, true);
        mb.Box(p + Vector3.up * 2.2f, new Vector3(w, 4.2f, d), q, fronts[^1], true, null, true); mb.Box(p + Vector3.up * (4.3f + h * 0.5f), new Vector3(w - 0.6f, h, d - 0.6f), q, front, true, null, true);
        int form = rng.Next(4);
        if (form == 0)
            mb.Gable(p + Vector3.up * (4.8f + h), new Vector3(w, 3.5f, d), q, steel, concrete);
        if (form == 1 || form == 3)
        {
            float upper = form == 1 ? 4f : 8f;
            mb.Box(p + q * new Vector3(-w * 0.11f, 4.7f + h + upper * 0.5f, 0),
                new Vector3(w * 0.64f, upper, d * 0.76f), q, fronts[0], false, null, true);
        }
        for (int floor = 1; floor < h / 4; floor += form == 2 ? 1 : 3)
            mb.Box(p + q * new Vector3(0, 4.3f + floor * 4f, d * 0.5f),
                new Vector3(w, 0.23f, 1.6f), q, concrete);
        mb.Box(p + Vector3.up * (4.5f + h), new Vector3(w, 0.5f, d), q, concrete); mb.Box(p + q * new Vector3(w * 0.15f, h + 5.8f, 0f), new Vector3(4f, 2.4f, 5f), q, steel);
    }

    static void Sheep(MeshBuilder mb, Vector3 p)
    {
        Material wool = mat(new Color(0.9f, 0.87f, 0.78f));
        for (int i = 0; i < 9; i++)
        {
            Vector3 at = Ground(p + new Vector3(R(-13f, 13f), 0f, R(-13f, 13f))); Quaternion q = Quaternion.Euler(0f, R(0f, 360f), 0f); bool eats = rng.Next(2) == 0;
            mb.Box(at + Vector3.up * 0.72f, new Vector3(0.62f, 0.58f, 1.1f), q, wool); mb.Box(at + Vector3.up * 0.78f, new Vector3(0.5f, 0.66f, 0.9f), q, wool); // two boxes round off the fleece
            mb.Box(at + q * new Vector3(0f, eats ? 0.38f : 0.98f, 0.72f), new Vector3(0.26f, 0.3f, 0.42f), q * Quaternion.Euler(eats ? 50f : 10f, 0f, 0f), dark);
            foreach (float x in new[] { -0.2f, 0.2f }) foreach (float z in new[] { -0.38f, 0.38f }) mb.Box(at + q * new Vector3(x, 0.22f, z), new Vector3(0.1f, 0.48f, 0.1f), q, dark);
        }
    }

    static void Umbrella(MeshBuilder mb, Vector3 p, Quaternion q)
    {
        Material c = mat(Cloth[rng.Next(Cloth.Length)]);
        mb.Cylinder(p, 0.05f, 0.05f, 2.4f, 5, white); mb.Cylinder(p + Vector3.up * 2f, 1.7f, 0.05f, 0.6f, 8, c);
        foreach (float s in new[] { -1.1f, 1.1f })
        {
            mb.Box(p + q * new Vector3(s, 0.35f, 0.2f), new Vector3(0.65f, 0.1f, 1.4f), q, white);
            mb.Box(p + q * new Vector3(s, 0.6f, -0.75f), new Vector3(0.65f, 0.1f, 0.8f), q * Quaternion.Euler(45f, 0f, 0f), c);
        }
    }

    // Hot pool with a bright rim, and steam drifting off it
    static void Pool(Transform root, MeshBuilder mb, Vector3 p, string kind)
    {
        float r = kind == "steam" ? 3f : 9f; float top = -99f; for (int i = 0; i < 12; i++) { Vector3 o = Quaternion.Euler(0f, i * 30f, 0f) * Vector3.forward * r; top = Mathf.Max(top, Island.GroundY(p + o)); } p.y = top + 0.05f;
        mb.Cylinder(p + Vector3.down * 1.6f, r + 2.4f, r + 0.7f, 1.65f, 24, mat(kind == "pool1" ? new Color(0.86f, 0.46f, 0.14f) : new Color(0.86f, 0.82f, 0.68f)), true);
        mb.Cylinder(p + Vector3.down * 1.5f, r + 0.2f, r + 0.2f, 1.62f, 24, mat(kind == "pool1" ? new Color(0.45f, 0.62f, 0.36f) : new Color(0.3f, 0.66f, 0.7f)));
        var go = new GameObject("Steam"); go.transform.SetParent(root, false); go.transform.position = p; go.layer = Landmarks.PropsLayer;
        var ps = go.AddComponent<ParticleSystem>(); ps.Stop();
        var main = ps.main; main.startLifetime = 7f; main.startSpeed = 1.6f; main.startSize = new ParticleSystem.MinMaxCurve(5f, 9f); main.startColor = new Color(1f, 1f, 1f, 0.22f); main.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f); main.maxParticles = 24; main.simulationSpace = ParticleSystemSimulationSpace.World; main.cullingMode = ParticleSystemCullingMode.Pause; main.prewarm = true;
        var em = ps.emission; em.rateOverTime = 3f; var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 8f; sh.radius = r * 0.6f; sh.rotation = new Vector3(-90f, 0f, 0f);
        var vel = ps.velocityOverLifetime; vel.enabled = true; vel.x = new ParticleSystem.MinMaxCurve(0.9f); vel.y = new ParticleSystem.MinMaxCurve(0.4f); vel.z = new ParticleSystem.MinMaxCurve(0.5f);
        var grow = ps.sizeOverLifetime; grow.enabled = true; grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.5f, 1f, 1.8f));
        var fade = ps.colorOverLifetime; fade.enabled = true; var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0f) }, new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0f, 1f) }); fade.color = g;
        go.GetComponent<ParticleSystemRenderer>().sharedMaterial = Resources.Load<Material>("SteamMat"); ps.Play();
    }

    static Material letters;

    // Green road sign with the town's name, facing the driver
    static void Sign(Transform root, MeshBuilder mb, Vector3 p, Quaternion q, string name)
    {
        float w = 1.6f + name.Length * 0.42f; Vector3 c = p + Vector3.up * 3f;
        foreach (float s in new[] { -1f, 1f }) mb.Cylinder(p + q * new Vector3(s * w * 0.36f, -0.6f, 0.08f), 0.07f, 0.07f, 4.1f, 6, steel, true);
        mb.Box(c, new Vector3(w + 0.14f, 1.44f, 0.06f), q, white); mb.Box(c + q * new Vector3(0f, 0f, -0.03f), new Vector3(w, 1.3f, 0.05f), q, green);
        var go = new GameObject("Sign " + name); go.layer = Landmarks.PropsLayer; go.transform.SetParent(root, false); go.transform.SetPositionAndRotation(c + q * new Vector3(0f, 0f, -0.07f), q);
        var t = go.AddComponent<TextMesh>(); t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); t.fontSize = 64; t.characterSize = 0.115f; t.anchor = TextAnchor.MiddleCenter; t.text = name;
        if (!letters) letters = new Material(Resources.Load<Material>("SignMat"));
        letters.mainTexture = t.font.material.mainTexture; go.GetComponent<MeshRenderer>().sharedMaterial = letters;
    }
}
