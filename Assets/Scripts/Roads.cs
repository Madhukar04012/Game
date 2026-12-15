using System.Collections.Generic;
using System.IO;
using UnityEngine;

// One road as baked by the editor (RoadFinder): path = a point every ~4.5 m for meshes, coarse = every ~18 m for driving logic.
public class Road
{
    public string name; public float width; public bool dirt;
    public List<Vector3> path, coarse; public bool[] bridge; // bridge: one flag per path point
}

public class Lake { public string name; public float level; public Rect area; public Color color; }

// A thing the baker placed: kind, where, and which way it faces.
public struct Spot { public string kind; public Vector3 pos; public float yaw; }

// Everything about the world that is not terrain, in one small file: Resources/World.bytes
public static class WorldFile
{
    public static void Save(string path, Road[] roads, List<Lake> lakes, List<Spot> spots, int trap)
    {
        using var w = new BinaryWriter(File.Create(path));
        void V(Vector3 v) { w.Write(v.x); w.Write(v.y); w.Write(v.z); }
        w.Write(trap); w.Write(roads.Length);
        foreach (var r in roads)
        {
            w.Write(r.name); w.Write(r.width); w.Write(r.dirt); w.Write(r.path.Count); w.Write(r.coarse.Count);
            for (int i = 0; i < r.path.Count; i++) { V(r.path[i]); w.Write(r.bridge[i]); }
            foreach (var c in r.coarse) V(c);
        }
        w.Write(lakes.Count); foreach (var l in lakes) { w.Write(l.name); w.Write(l.level); w.Write(l.area.x); w.Write(l.area.y); w.Write(l.area.width); w.Write(l.area.height); V(new Vector3(l.color.r, l.color.g, l.color.b)); }
        w.Write(spots.Count); foreach (var s in spots) { w.Write(s.kind); V(s.pos); w.Write(s.yaw); }
    }

    public static void Load(byte[] data, out Road[] roads, out List<Lake> lakes, out List<Spot> spots, out int trap)
    {
        using var r = new BinaryReader(new MemoryStream(data));
        Vector3 V() => new(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
        trap = r.ReadInt32(); roads = new Road[r.ReadInt32()];
        for (int k = 0; k < roads.Length; k++)
        {
            var o = roads[k] = new Road { name = r.ReadString(), width = r.ReadSingle(), dirt = r.ReadBoolean() }; int n = r.ReadInt32(), m = r.ReadInt32();
            o.path = new List<Vector3>(n); o.bridge = new bool[n]; o.coarse = new List<Vector3>(m);
            for (int i = 0; i < n; i++) { o.path.Add(V()); o.bridge[i] = r.ReadBoolean(); }
            for (int i = 0; i < m; i++) o.coarse.Add(V());
        }
        lakes = new List<Lake>(); for (int n = r.ReadInt32(); n > 0; n--) { var l = new Lake { name = r.ReadString(), level = r.ReadSingle(), area = new Rect(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle()) }; var c = V(); l.color = new Color(c.x, c.y, c.z); lakes.Add(l); }
        spots = new List<Spot>(); for (int n = r.ReadInt32(); n > 0; n--) spots.Add(new Spot { kind = r.ReadString(), pos = V(), yaw = r.ReadSingle() });
    }
}
