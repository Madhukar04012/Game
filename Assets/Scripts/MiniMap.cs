using UnityEngine;
using UnityEngine.UI;

// Whole-island picture (baked by IslandBaker), with event markers and a live player dot.
public class MiniMap : MonoBehaviour
{
    static readonly Rect Area = new(Island.Origin.x, Island.Origin.z, Island.Size, Island.Size); // world metres (x, z)
    RectTransform dot, frame;

    public void Build(RectTransform rt)
    {
        frame = rt;
        var img = gameObject.AddComponent<RawImage>();
        img.texture = Resources.Load<Texture2D>("MapTex");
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
}
