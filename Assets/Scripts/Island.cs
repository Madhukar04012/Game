using UnityEngine;

// Size and lookup of the baked land (metres). Two square terrains, one behind the other: the North Island half
// and the South Island half. The shape comes from real New Zealand data in the editor (NzMap, IslandBaker).
public static class Island
{
    public const float Size = 9216f, Length = Size * 2f, MinY = -30f, MaxY = 450f, SeaY = -1.5f;
    public static readonly Vector3 Origin = new(-4000f, MinY, -6000f);
    public static Terrain[] Parts;

    public static float GroundY(Vector3 p) => Parts[p.z < Origin.z + Size ? 0 : 1].SampleHeight(p) + MinY;

    // Kind of ground per 4.5 m square, baked next to the paint (Resources/Ground.bytes)
    public const int KindW = 1024, KindH = 2048;
    static byte[] kinds;
    public static Ground KindAt(Vector3 p)
    {
        kinds ??= Resources.Load<TextAsset>("Ground").bytes;
        int x = Mathf.Clamp((int)((p.x - Origin.x) / Size * KindW), 0, KindW - 1), z = Mathf.Clamp((int)((p.z - Origin.z) / Length * KindH), 0, KindH - 1);
        return (Ground)kinds[z * KindW + x];
    }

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
}
