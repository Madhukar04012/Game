using UnityEngine;

// Size and lookup of the baked land (metres). Two square terrains, one behind the other: the North Island half
// and the South Island half. The shape comes from real New Zealand data in the editor (NzMap, IslandBaker).
public static class Island
{
    public const float Size = 4608f, Length = Size * 2f, MinY = -30f, MaxY = 450f, SeaY = -1.5f;
    public static readonly Vector3 Origin = new(-2030f, MinY, -950f);
    public static Terrain[] Parts;

    public static float GroundY(Vector3 p) => Parts[p.z < Origin.z + Size ? 0 : 1].SampleHeight(p) + MinY;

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
