using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Turns CarTools/out/<Id>.bin (written by CarTools/export.py) into meshes, materials and the prefab Assets/Cars/Resources/CarModels/<Id>.prefab.
// Keeps what the game relies on: prefab path and GUID, Wheel_FL/FR/RL/RR at the axle centres, and one paint material whose name ends in _Paint.
// Only cars that have an exported file are touched.
public static class CarV2Builder
{
    public const string Root = "Assets/Cars/V2", Prefabs = "Assets/Cars/Resources/CarModels";
    [System.Serializable] public class MeshInfo { public string name; public int lod, verts, tris, vo, io; public int[] sub; }
    [System.Serializable] public class Socket { public string name; public float x, y, z; }
    [System.Serializable] public class Info { public string id, finish; public MeshInfo[] meshes; public float track, front, rear, radius; public float[] paint; public Socket[] sockets; }
    static string Out => Path.GetFullPath(Path.Combine(Application.dataPath, "../CarTools/out"));
    public static readonly float[] Screen = { 0.55f, 0.2f, 0.075f, 0.025f, 0.006f }; // share of the screen height where each level ends; QualityTiers' LOD bias shifts them per device

    public static string[] Ids() // -cars VexaGT,OrinStradale on the command line, else every exported car
    {
        var a = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(a, "-cars");
        return i >= 0 && i + 1 < a.Length ? a[i + 1].Split(',') : Directory.GetFiles(Out, "*.json").Select(Path.GetFileNameWithoutExtension).ToArray();
    }
    public static bool Has(string id) => Directory.Exists($"{Root}/{id}");

    [MenuItem("Apex Coast/Build Redesigned Cars")]
    public static void Build() { foreach (var id in Ids()) BuildCar(id); AssetDatabase.SaveAssets(); }

    // ---- materials ----
    static T Keep<T>(string path, System.Func<T> make) where T : Object { var o = AssetDatabase.LoadAssetAtPath<T>(path); if (!o) { Directory.CreateDirectory(Path.GetDirectoryName(path)); o = make(); AssetDatabase.CreateAsset(o, path); } return o; }
    static Material Mat(string path, string shader) { var s = Shader.Find(shader); if (!s) throw new System.Exception("Missing shader " + shader); var m = Keep(path, () => new Material(s)); m.shader = s; return m; }
    static Texture2D Tex(string name, bool mips)
    {
        string p = $"Assets/Cars/Textures/{name}.png"; AssetDatabase.ImportAsset(p); var t = (TextureImporter)AssetImporter.GetAtPath(p);
        if (t.sRGBTexture || t.maxTextureSize != 1024) { t.sRGBTexture = false; t.mipmapEnabled = mips; t.wrapMode = TextureWrapMode.Repeat; t.anisoLevel = 4; t.maxTextureSize = 1024; t.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = true, maxTextureSize = 1024, format = TextureImporterFormat.ASTC_5x5 }); t.SaveAndReimport(); }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
    }
    public static (Material detail, Material glass) Shared()
    {
        var pat = Tex("CarPattern", true); var d = Mat($"{Root}/Shared/CarDetail.mat", "ApexCoast/CarDetail"); d.SetTexture("_Pattern", pat); d.SetTexture("_Tyre", Tex("CarTyre", true)); d.enableInstancing = false;
        var g = Mat($"{Root}/Shared/CarGlass.mat", "ApexCoast/CarGlass"); g.SetTexture("_Pattern", pat); g.SetColor("_Tint", new Color(.012f, .018f, .022f, .42f)); EditorUtility.SetDirty(d); EditorUtility.SetDirty(g); return (d, g);
    }
    // metal, base smoothness, coat, coat smoothness, flakes, weave
    public static readonly Dictionary<string, float[]> Finishes = new()
    {
        ["gloss"] = new[] { 0f, .6f, 1f, .97f, 0f, 0f }, ["metallic"] = new[] { .65f, .6f, 1f, .97f, .6f, 0f }, ["pearl"] = new[] { .35f, .62f, 1f, .98f, .35f, 0f }, ["matte"] = new[] { .1f, .25f, .12f, .45f, 0f, 0f }, ["satin"] = new[] { .5f, .5f, .45f, .72f, .15f, 0f },
        ["brushed"] = new[] { 1f, .68f, .2f, .8f, 0f, 3f }, ["polished"] = new[] { 1f, .95f, 0f, .97f, 0f, 0f }, ["carbon"] = new[] { .3f, .6f, 1f, .97f, 0f, 1f }, ["forged"] = new[] { .3f, .55f, 1f, .96f, 0f, 2f },
    };
    public static void SetFinish(Material m, string finish) { var f = Finishes[finish]; var n = new[] { "_Metal", "_Smooth", "_Coat", "_CoatSmooth", "_Flake", "_Weave" }; for (int i = 0; i < n.Length; i++) m.SetFloat(n[i], f[i]); m.SetColor("_Pearl", finish == "pearl" ? new Color(.75f, .85f, 1f, .55f) : new Color(1, 1, 1, 0)); }

    // ---- meshes ----
    static Mesh Load(MeshInfo mi, byte[] d, string name, bool mirror)
    {
        var m = new Mesh { name = name }; const int S = 28; var v = new byte[mi.verts * S]; System.Array.Copy(d, mi.vo, v, 0, v.Length);
        if (mirror) for (int i = 0; i < mi.verts; i++) { v[i * S + 3] ^= 0x80; short nx = System.BitConverter.ToInt16(v, i * S + 12); System.BitConverter.GetBytes((short)-nx).CopyTo(v, i * S + 12); }
        m.SetVertexBufferParams(mi.verts, new VertexAttributeDescriptor(VertexAttribute.Position), new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.SNorm16, 4), new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4), new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float16, 2));
        m.SetVertexBufferData(v, 0, 0, v.Length); int n = mi.sub.Sum(); var ix = new int[n]; System.Buffer.BlockCopy(d, mi.io, ix, 0, n * 4);
        if (!mirror) for (int i = 0; i < n; i += 3) (ix[i + 1], ix[i + 2]) = (ix[i + 2], ix[i + 1]); // Blender to Unity swaps handedness; the mirrored side swaps it back
        m.indexFormat = mi.verts > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16; int used = mi.sub.Count(c => c > 0); m.subMeshCount = used; int at = 0, k = 0;
        foreach (int c in mi.sub) { if (c == 0) continue; m.SetTriangles(ix, at, c, k++, false); at += c; }
        var P = m.vertices; var N = m.normals; int inward = 0;
        for (int i = 0; i < n; i += 3) if (Vector3.Dot(Vector3.Cross(P[ix[i + 1]] - P[ix[i]], P[ix[i + 2]] - P[ix[i]]), N[ix[i]] + N[ix[i + 1]] + N[ix[i + 2]]) < 0) inward++;
        if (inward > n / 3 * 0.1f) throw new System.Exception($"[Cars] {name}: {inward} of {n / 3} triangles face against their normals");
        m.RecalculateBounds(); m.Optimize(); return m;
    }

    static void BuildCar(string id)
    {
        var info = JsonUtility.FromJson<Info>(File.ReadAllText($"{Out}/{id}.json")); var data = File.ReadAllBytes($"{Out}/{id}.bin"); var (detail, glass) = Shared();
        var paint = Mat($"{Prefabs}/Materials/{id}_Paint.mat", "ApexCoast/CarPaint"); paint.SetTexture("_Pattern", detail.GetTexture("_Pattern")); paint.SetColor("_BaseColor", new Color(info.paint[0], info.paint[1], info.paint[2]).gamma); SetFinish(paint, info.finish); EditorUtility.SetDirty(paint);
        Directory.CreateDirectory($"{Root}/{id}"); string store = $"{Root}/{id}/{id}_Meshes.asset"; AssetDatabase.DeleteAsset(store); Mesh first = null;
        Mesh Save(Mesh m) { m.UploadMeshData(false); var so = new SerializedObject(m); so.FindProperty("m_IsReadable").boolValue = false; so.ApplyModifiedPropertiesWithoutUndo(); if (!first) AssetDatabase.CreateAsset(first = m, store); else AssetDatabase.AddObjectToAsset(m, store); return m; }

        var root = new GameObject(id); Transform Child(Transform p, string n, Vector3 at = default) { var t = new GameObject(n).transform; t.SetParent(p, false); t.localPosition = at; return t; }
        var body = Child(root.transform, "Body"); var wheels = new Transform[4]; var calipers = new Transform[4]; string[] wn = { "Wheel_FL", "Wheel_FR", "Wheel_RL", "Wheel_RR" };
        for (int i = 0; i < 4; i++) { wheels[i] = Child(root.transform, wn[i], new Vector3(i % 2 == 0 ? -info.track : info.track, info.radius, i < 2 ? info.front : info.rear)); calipers[i] = Child(wheels[i], "Caliper"); }
        var lods = new LOD[5]; var lamps = new List<Renderer>(); var slots = new List<int>();
        for (int l = 0; l < 5; l++)
        {
            var rs = new List<Renderer>();
            foreach (var mi in info.meshes.Where(x => x.lod == l))
            {
                var mats = new List<Material>(); if (mi.sub[0] > 0) mats.Add(paint); if (mi.sub[1] > 0) mats.Add(detail); if (mi.sub[2] > 0) mats.Add(glass);
                Renderer Part(Transform p, Mesh m) { var t = Child(p, $"{mi.name}_LOD{l}"); t.gameObject.AddComponent<MeshFilter>().sharedMesh = m; var r = t.gameObject.AddComponent<MeshRenderer>(); r.sharedMaterials = mats.ToArray(); if (l == 4) r.shadowCastingMode = ShadowCastingMode.Off; rs.Add(r); return r; }
                if (mi.name == "Body") { var r = Part(body, Save(Load(mi, data, $"{id}_Body_LOD{l}", false))); lamps.Add(r); slots.Add(mats.IndexOf(detail)); continue; }
                var left = Save(Load(mi, data, $"{id}_{mi.name}L_LOD{l}", false)); var right = Save(Load(mi, data, $"{id}_{mi.name}R_LOD{l}", true));
                for (int i = 0; i < 4; i++) Part(mi.name == "Caliper" ? calipers[i] : wheels[i], i % 2 == 0 ? left : right);
            }
            lods[l] = new LOD(Screen[l], rs.ToArray());
        }
        var sockets = Child(root.transform, "Sockets"); foreach (var s in info.sockets) Child(sockets, s.name, new Vector3(s.x, s.y, s.z)); // attachment points for later customisation
        var group = root.AddComponent<LODGroup>(); group.SetLODs(lods); group.RecalculateBounds();
        var cv = root.AddComponent<CarVisuals>(); cv.wheels = wheels; cv.calipers = calipers; cv.lamps = lamps.ToArray(); cv.lampSlot = slots.ToArray();
        PrefabUtility.SaveAsPrefabAsset(root, $"{Prefabs}/{id}.prefab"); Object.DestroyImmediate(root);
        Debug.Log($"[Cars] {id}: " + string.Join(", ", Enumerable.Range(0, 5).Select(l => $"LOD{l} {info.meshes.Where(m => m.lod == l).Sum(m => m.tris * (m.name == "Body" ? 1 : 4))}")) + $" tris, {new FileInfo(store).Length / 1048576f:0.0} MB source");
    }
}
