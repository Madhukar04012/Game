using UnityEngine;
using UnityEngine.UI;

// Whole-map picture painted once from the Level data, with event markers and a live player dot.
public class MiniMap : MonoBehaviour
{
    static readonly Rect Area = new(-360f, -460f, 3320f, 1820f); // world metres (x, z)
    const float Scale = 0.1f; // pixels per metre
    RectTransform dot, frame;

    public void Build(RectTransform rt)
    {
        frame = rt;
        int w = (int)(Area.width * Scale), h = (int)(Area.height * Scale);
        var px = new Color32[w * h];
        Fill(px, w, h, Area, new Color32(30, 95, 150, 190));
        Color32 land = new(95, 125, 70, 210), road = new(235, 235, 235, 255);
        Fill(px, w, h, Level.LandWest, land);
        Fill(px, w, h, Level.LandEast, land);
        Fill(px, w, h, Level.Harbour, new Color32(120, 120, 125, 230));
        for (int i = 0; i <= 10; i++)
        {
            Fill(px, w, h, new Rect(i * 100f - 5f, 0f, 10f, 1000f), new Color32(160, 160, 165, 255));
            Fill(px, w, h, new Rect(0f, i * 100f - 5f, 1000f, 10f), new Color32(160, 160, 165, 255));
        }
        Line(px, w, h, Level.TrailPath, new Color32(170, 120, 70, 255), 15f);
        Line(px, w, h, Level.HighwayPath, road, 30f);

        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        tex.SetPixels32(px);
        tex.Apply(false, true);
        var img = gameObject.AddComponent<RawImage>();
        img.texture = tex;
        img.raycastTarget = false;

        Dot(Level.HighwayPath[2], new Color(0.2f, 0.9f, 0.3f), 16f);          // sprint
        Dot(Level.DriftArea.center, new Color(1f, 0.6f, 0.1f), 16f);          // drift
        Dot(Level.RampBase, new Color(1f, 0.9f, 0.2f), 16f);                  // jump
        Dot(Level.HighwayPath[Level.TrapIndex], new Color(0.1f, 0.5f, 1f), 16f); // speed trap
        dot = Dot(Vector3.zero, Color.red, 14f);
    }

    void Update()
    {
        if (World.I.Car) dot.anchoredPosition = ToMap(World.I.Car.transform.position);
    }

    Vector2 ToMap(Vector3 p) => new(
        Mathf.Clamp01((p.x - Area.xMin) / Area.width) * frame.sizeDelta.x,
        Mathf.Clamp01((p.z - Area.yMin) / Area.height) * frame.sizeDelta.y);

    RectTransform Dot(Vector3 world, Color c, float size)
    {
        var go = new GameObject("Dot", typeof(RectTransform), typeof(Image));
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(frame, false);
        rt.anchorMin = rt.anchorMax = Vector2.zero;
        rt.sizeDelta = Vector2.one * size;
        rt.anchoredPosition = ToMap(world);
        go.GetComponent<Image>().color = c;
        go.GetComponent<Image>().raycastTarget = false;
        return rt;
    }

    static void Fill(Color32[] px, int w, int h, Rect r, Color32 c)
    {
        int x0 = Mathf.Max(0, (int)((r.xMin - Area.xMin) * Scale)), x1 = Mathf.Min(w, Mathf.CeilToInt((r.xMax - Area.xMin) * Scale));
        int y0 = Mathf.Max(0, (int)((r.yMin - Area.yMin) * Scale)), y1 = Mathf.Min(h, Mathf.CeilToInt((r.yMax - Area.yMin) * Scale));
        for (int y = y0; y < y1; y++) for (int x = x0; x < x1; x++) px[y * w + x] = c;
    }

    static void Line(Color32[] px, int w, int h, System.Collections.Generic.List<Vector3> pts, Color32 c, float width)
    {
        for (int i = 0; i < pts.Count - 1; i++)
            for (float t = 0f; t < 1f; t += 0.2f)
            {
                Vector3 p = Vector3.Lerp(pts[i], pts[i + 1], t);
                Fill(px, w, h, new Rect(p.x - width * 0.5f, p.z - width * 0.5f, width, width), c);
            }
    }
}
