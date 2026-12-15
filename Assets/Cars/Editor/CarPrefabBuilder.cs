using System.IO;
using UnityEditor;
using UnityEngine;

// Builds Assets/Cars/Resources/CarModels/<Id>.prefab from the OBJ meshes that CarDesign/make_cars.py writes.
// Each prefab: Body with a 3-level LODGroup, plus Wheel_FL/FR/RL/RR pivots (one per wheel, centred on the axle).
// Origin is on the ground at the middle of the wheelbase, z forward.
public static class CarPrefabBuilder
{
    const string Models = "Assets/Cars/Models";
    const string Prefabs = "Assets/Cars/Resources/CarModels";

    [System.Serializable] class Game { public float halfTrack, frontAxle, rearAxle, wheelRadius; }
    [System.Serializable] class Car { public string id, name, paint; public Game game; }
    [System.Serializable] class Data { public Car[] cars; }

    [MenuItem("Apex Coast/Build Car Prefabs")]
    public static void Build()
    {
        var data = JsonUtility.FromJson<Data>(File.ReadAllText(Models + "/cars.json"));
        Directory.CreateDirectory(Prefabs);
        foreach (var c in data.cars) if (!CarV2Builder.Has(c.id)) BuildCar(c); // redesigned cars come from CarV2Builder
        AssetDatabase.SaveAssets();
        Debug.Log($"CarPrefabBuilder: built {data.cars.Length} car prefabs in {Prefabs}");
    }

    static Material Mat(string carId, string name, Color col, float smooth, float metal = 0)
    {
        string path = $"{Prefabs}/Materials/{carId}_{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            Directory.CreateDirectory($"{Prefabs}/Materials");
            m = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            AssetDatabase.CreateAsset(m, path);
        }
        m.color = col;
        m.SetFloat("_Smoothness", smooth);
        m.SetFloat("_Metallic", metal);
        EditorUtility.SetDirty(m);
        return m;
    }

    static void Glow(Material m, Color c)
    {
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", c);
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        EditorUtility.SetDirty(m);
    }

    static Mesh LoadMesh(string path)
    {
        foreach (var o in AssetDatabase.LoadAllAssetsAtPath(path))
            if (o is Mesh m) return m;
        throw new FileNotFoundException("No mesh in " + path);
    }

    static void BuildCar(Car c)
    {
        ColorUtility.TryParseHtmlString(c.paint, out var paint);
        // submesh order = sorted material names written by make_cars.py
        var body = new[] { Mat(c.id, "Glass", new Color(.1f, .14f, .18f), .9f), Mat(c.id, "Lights", new Color(.95f, .93f, .82f), .9f),
                           Mat(c.id, "Paint", paint, .75f, .3f), Mat(c.id, "TailLights", new Color(.8f, .06f, .08f), .9f), Mat(c.id, "Trim", new Color(.12f, .12f, .13f), .3f) };
        Glow(body[1], new Color(1f, .95f, .8f) * 1.5f); // head lamps
        Glow(body[3], new Color(1f, .05f, .05f) * 1.2f); // tail lamps
        var wheel = new[] { Mat(c.id, "Rim", new Color(.7f, .72f, .75f), .6f, .8f), Mat(c.id, "Tyre", new Color(.06f, .06f, .06f), .15f) };

        var root = new GameObject(c.id);
        var lods = new LOD[3];
        var bodyGo = new GameObject("Body");
        bodyGo.transform.SetParent(root.transform, false);
        var wheelPivots = new Transform[4];
        string[] wn = { "Wheel_FL", "Wheel_FR", "Wheel_RL", "Wheel_RR" };
        for (int w = 0; w < 4; w++)
        {
            var p = new GameObject(wn[w]).transform;
            p.SetParent(root.transform, false);
            p.localPosition = new Vector3(w % 2 == 0 ? -c.game.halfTrack : c.game.halfTrack, c.game.wheelRadius, w < 2 ? c.game.frontAxle : c.game.rearAxle);
            wheelPivots[w] = p;
        }
        float[] screen = { .25f, .08f, .015f };
        for (int i = 0; i < 3; i++)
        {
            var rs = new Renderer[5];
            rs[0] = Part($"LOD{i}", bodyGo.transform, LoadMesh($"{Models}/{c.id}/{c.id}_Body_LOD{i}.obj"), body);
            var wm = LoadMesh($"{Models}/{c.id}/{c.id}_Wheel_LOD{i}.obj");
            for (int w = 0; w < 4; w++) rs[w + 1] = Part($"LOD{i}", wheelPivots[w], wm, wheel);
            lods[i] = new LOD(screen[i], rs);
        }
        var group = root.AddComponent<LODGroup>();
        group.SetLODs(lods);
        group.RecalculateBounds();
        PrefabUtility.SaveAsPrefabAsset(root, $"{Prefabs}/{c.id}.prefab");
        Object.DestroyImmediate(root);
    }

    static Renderer Part(string name, Transform parent, Mesh mesh, Material[] mats)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterials = mats;
        return r;
    }
}
