using System.IO;
using UnityEditor;
using UnityEngine;

// Renders a 3/4 front and 3/4 rear PNG of every car prefab to CarDesign/renders (for the design page).
public static class CarPreviewShot
{
    [MenuItem("Apex Coast/Render Car Previews")]
    public static void Render()
    {
        CarPrefabBuilder.Build();
        string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../CarDesign/renders"));
        Directory.CreateDirectory(outDir);
        var rt = new RenderTexture(960, 540, 24) { antiAliasing = 4 };
        var tex = new Texture2D(960, 540, TextureFormat.RGB24, false);
        var lightGo = new GameObject("Sun");
        var light = lightGo.AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1.3f;
        lightGo.transform.rotation = Quaternion.Euler(40, -30, 0);
        RenderSettings.ambientLight = new Color(.55f, .6f, .7f);
        var camGo = new GameObject("Cam");
        var cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(.86f, .9f, .94f);
        cam.fieldOfView = 30;
        cam.targetTexture = rt;
        var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.transform.localScale = Vector3.one * 3;
        DynamicGI.UpdateEnvironment();
        cam.Render(); // warm-up frame: the first render otherwise comes out with unsettled lighting
        foreach (var path in Directory.GetFiles("Assets/Cars/Resources/CarModels", "*.prefab"))
        {
            var car = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path));
            string id = Path.GetFileNameWithoutExtension(path);
            var b = car.GetComponent<LODGroup>().GetLODs()[0].renderers[0].bounds;
            float k = Mathf.Max(b.size.z / 4.4f, b.size.y / 1.6f, 1f); // pull back for big vans and trucks
            foreach (var (tag, pos) in new[] { ("front", new Vector3(5.2f, 2.2f, 6.5f)), ("rear", new Vector3(-5.5f, 2.0f, -6.2f)) })
            {
                cam.transform.position = b.center + (pos - new Vector3(0, .55f, 0)) * k;
                cam.transform.LookAt(b.center);
                cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, 960, 540), 0, 0);
                File.WriteAllBytes($"{outDir}/{id}_{tag}.png", tex.EncodeToPNG());
            }
            Object.DestroyImmediate(car);
        }
        RenderTexture.active = null;
        Object.DestroyImmediate(ground); Object.DestroyImmediate(camGo); Object.DestroyImmediate(lightGo);
        Debug.Log("CarPreviewShot: wrote renders to " + outDir);
    }
}
