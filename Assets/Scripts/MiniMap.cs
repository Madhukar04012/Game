using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// The part of the country around the car (picture baked by IslandBaker), north up, with event markers and the player in the
// middle. The game's +z points south and +x west, so the picture is drawn turned by 180 degrees.
public class MiniMap : MonoBehaviour
{
    const float View = 1500f; // metres across
    RawImage img; RectTransform frame, me;
    readonly List<(RectTransform dot, Vector3 at)> marks = new();

    public void Build(RectTransform rt)
    {
        frame = rt;
        img = gameObject.AddComponent<RawImage>();
        img.texture = Resources.Load<Texture2D>("MapTex");
        img.raycastTarget = false;

        void Mark(Vector3 at, Color c) => marks.Add((Dot(c, 16f), at));
        Mark(Level.HighwayPath[2], new Color(0.2f, 0.9f, 0.3f));              // sprint
        Mark(Level.DriftArea.center, new Color(1f, 0.6f, 0.1f));              // drift
        Mark(Level.RampBase, new Color(1f, 0.9f, 0.2f));                      // jump
        Mark(Level.HighwayPath[Level.TrapIndex], new Color(0.1f, 0.5f, 1f));  // speed trap
        me = Dot(Color.red, 12f); Dot(Color.white, 6f, me).anchoredPosition = new Vector2(0f, 9f); // small nose: which way the car points
    }

    void Update()
    {
        if (!World.I.Car) return;
        Transform car = World.I.Car.transform; Vector3 p = car.position; float w = View / Island.Size, h = View / Island.Length;
        img.uvRect = new Rect((p.x - Island.Origin.x) / Island.Size + w * 0.5f, (p.z - Island.Origin.z) / Island.Length + h * 0.5f, -w, -h);
        me.localRotation = Quaternion.Euler(0f, 0f, 180f - car.eulerAngles.y);
        float half = frame.sizeDelta.x * 0.5f - 10f;
        foreach (var (dot, at) in marks) // events off the map stick to its edge
        {
            Vector2 o = new Vector2(p.x - at.x, p.z - at.z) * (frame.sizeDelta.x / View);
            dot.anchoredPosition = new Vector2(Mathf.Clamp(o.x, -half, half), Mathf.Clamp(o.y, -half, half));
        }
    }

    RectTransform Dot(Color c, float size, RectTransform parent = null)
    {
        var go = new GameObject("Dot", typeof(RectTransform), typeof(Image));
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent ? parent : frame, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = Vector2.one * size;
        go.GetComponent<Image>().color = c;
        go.GetComponent<Image>().raycastTarget = false;
        return rt;
    }
}
