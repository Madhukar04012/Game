using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

// Before every build: moves the trees out of the terrains into Resources/Trees0+1.bytes for TreeField. A terrain keeps
// a hidden crash shape for every tree, which costs far more memory than the trees themselves.
public class TreeStore : IPreprocessBuildWithReport
{
    public int callbackOrder => 0;

    public void OnPreprocessBuild(BuildReport report)
    {
        for (int i = 0; i < 2; i++)
        {
            var data = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Resources/Island{i}.prefab").GetComponent<Terrain>().terrainData;
            var trees = data.treeInstances; string file = $"Assets/Resources/Trees{i}.bytes";
            if (trees.Length == 0) { if (!File.Exists(file)) throw new BuildFailedException($"{file} is missing and the terrain has no trees: run Bake Island"); continue; } // already moved
            using (var w = new BinaryWriter(File.Create(file)))
            {
                w.Write(trees.Length);
                foreach (var t in trees)
                {
                    foreach (float v in new[] { t.position.x, t.position.y, t.position.z }) w.Write((ushort)(Mathf.Clamp01(v) * 65535f + 0.5f)); // steps of 14 cm across, 1 cm up
                    w.Write((byte)t.prototypeIndex); w.Write((byte)(Mathf.Repeat(t.rotation / (2f * Mathf.PI), 1f) * 256f));
                    w.Write(Mathf.FloatToHalf(t.widthScale)); w.Write(Mathf.FloatToHalf(t.heightScale));
                }
            }
            AssetDatabase.ImportAsset(file);
            data.treeInstances = new TreeInstance[0]; EditorUtility.SetDirty(data); AssetDatabase.SaveAssetIfDirty(data);
            Debug.Log($"[trees] moved {trees.Length} trees of Island{i} to {file}");
        }
    }
}
