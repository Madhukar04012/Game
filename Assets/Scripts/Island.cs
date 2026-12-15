using UnityEngine;

// Shape of the island (metres). The editor bakes this into Resources/Island.asset (IslandBaker);
// at runtime only the baked terrain is used.
public static class Island
{
    public const float Size = 5000f, MinY = -30f, MaxY = 560f, SeaY = -1.5f;
    public static readonly Vector3 Origin = new(-1200f, MinY, -1500f);
    public static Terrain Terrain;

    public static float GroundY(Vector3 p) => Terrain.SampleHeight(p) + MinY;

    public static float Fbm(float x, float z, int octaves)
    {
        float v = 0f, a = 0.5f, sum = 0f;
        for (int i = 0; i < octaves; i++)
        {
            v += a * Mathf.PerlinNoise(x + 37.2f * i + 500f, z + 91.7f * i + 500f);
            sum += a; a *= 0.5f; x *= 2.03f; z *= 2.03f;
        }
        return v / sum;
    }

    static float Step(float a, float b, float v) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, v));

    // Height before roads are cut in.
    public static float Height(float x, float z)
    {
        float wx = x + 520f * (Fbm(x / 800f, z / 800f, 3) - 0.5f), wz = z + 520f * (Fbm(x / 800f + 40f, z / 800f + 80f, 3) - 0.5f);
        float ex = (wx - 1300f) / 2250f, ez = (wz - 1000f) / 2250f;
        float e = 1f - Mathf.Sqrt(ex * ex + ez * ez); // 1 at the centre, 0 at the shore

        float h = Mathf.Lerp(-26f, 4f, Step(-0.08f, 0.045f, e));
        h += Step(0.03f, 0.4f, e) * Fbm(x / 420f, z / 420f, 5) * 42f;

        // Mountain range in the north, a smaller massif in the west
        float ridge = 0f, amp = 0.5f, f = 1f / 620f;
        for (int i = 0; i < 6; i++)
        {
            float r = 1f - Mathf.Abs(2f * Mathf.PerlinNoise(x * f + 300f + i * 17f, z * f + 700f + i * 31f) - 1f);
            ridge += r * r * amp; amp *= 0.48f; f *= 2.1f;
        }
        float north = Mathf.Exp(-Sq((x - 1400f) / 1150f) - Sq((z - 2300f) / 680f));
        float west = Mathf.Exp(-Sq((x + 250f) / 380f) - Sq((z - 1750f) / 420f));
        h += Step(0.04f, 0.28f, e) * (north * (60f + 560f * ridge * ridge) + west * (30f + 230f * ridge * ridge));

        // Bay under the bridge, and open water south of the harbour quay
        float wild = Mathf.Clamp01(Mathf.Max(z - 40f, -z - 210f) / 120f); // ragged shore, except right at the bridge
        float w = 135f * Step(430f, 60f, z) + Mathf.Max(0f, -z - 130f) * 0.5f + wild * 150f * (Fbm(x / 170f + 60f, z / 170f, 3) - 0.5f);
        if (w > 1f) h = Mathf.Lerp(h, Mathf.Min(h, -15f), Step(1.3f, 0.8f, Mathf.Abs(x - 1800f) / w));
        float quay = Step(-160f, -215f, z) * Step(-230f, -60f, x) * Step(1230f, 1060f, x);
        h = Mathf.Lerp(h, Mathf.Min(h, -13f), quay);

        // Flat ground for the city and harbour (sharp edge at the quay wall)
        float dx = Mathf.Max(-14f - x, x - 1014f, 0f), dn = Mathf.Max(0f, z - 1014f), ds = Mathf.Max(0f, -156f - z) * 25f;
        float d = Mathf.Sqrt(dx * dx + dn * dn + ds * ds);
        return Mathf.Lerp(-0.15f, h, Step(0f, 170f, d));
    }

    static float Sq(float v) => v * v;
}
