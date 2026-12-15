using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

// Checks the redesigned cars and writes CarDesign/renders_v2/validation.txt. Throws if anything fails, so a batch run stops.
public static class CarValidator
{
    static readonly (int lo, int hi)[] Budget = { (45000, 75000), (20000, 35000), (8000, 15000), (1500, 4000), (300, 800) };

    [MenuItem("Apex Coast/Check Redesigned Cars")]
    public static void Run()
    {
        var o = new StringBuilder(); int bad = 0; void Check(bool ok, string s) { o.AppendLine((ok ? "pass  " : "FAIL  ") + s); if (!ok) bad++; }
        foreach (var id in CarV2Builder.Ids())
        {
            o.AppendLine($"== {id}"); var p = AssetDatabase.LoadAssetAtPath<GameObject>($"{CarV2Builder.Prefabs}/{id}.prefab"); Check(p, "prefab loads"); if (!p) continue;
            var spec = AssetDatabase.FindAssets("t:CarSpec").Select(g => AssetDatabase.LoadAssetAtPath<CarSpec>(AssetDatabase.GUIDToAssetPath(g))).FirstOrDefault(s => s.name.EndsWith("_" + id)); Check(spec && spec.model == p, "the game's car entry points at this prefab");
            string[] wn = { "Wheel_FL", "Wheel_FR", "Wheel_RL", "Wheel_RR" };
            for (int i = 0; spec && i < 4; i++) { var w = p.transform.Find(wn[i]); Check(w && (w.localPosition - new Vector3(i % 2 == 0 ? -spec.halfTrack : spec.halfTrack, spec.wheelRadius, i < 2 ? spec.frontAxle : spec.rearAxle)).magnitude < .006f, $"{wn[i]} sits on the physics axle"); }
            var lods = p.GetComponent<LODGroup>().GetLODs(); Check(lods.Length == 5, "five detail levels"); long mem = 0;
            for (int l = 0; l < lods.Length; l++)
            {
                var rs = lods[l].renderers; Check(rs.All(r => r && r.sharedMaterials.All(m => m && m.shader && m.shader.isSupported && !ShaderUtil.ShaderHasError(m.shader))), $"LOD{l} materials and shaders"); var ms = rs.Select(r => r.GetComponent<MeshFilter>().sharedMesh).ToArray(); Check(ms.All(m => m), $"LOD{l} meshes"); if (ms.Any(m => !m)) continue;
                long t = ms.Sum(m => Enumerable.Range(0, m.subMeshCount).Sum(s => (long)m.GetIndexCount(s))) / 3; int v = ms.Sum(m => m.vertexCount), dc = rs.Sum(r => r.sharedMaterials.Length); Check(t >= Budget[l].lo && t <= Budget[l].hi, $"LOD{l} {t:n0} triangles (target {Budget[l].lo:n0}-{Budget[l].hi:n0}), {v:n0} vertices, {dc} draw calls, {rs.SelectMany(r => r.sharedMaterials).Distinct().Count()} materials");
                mem += ms.Distinct().Sum(m => (long)m.vertexCount * 28 + Enumerable.Range(0, m.subMeshCount).Sum(s => (long)m.GetIndexCount(s)) * (m.indexFormat == UnityEngine.Rendering.IndexFormat.UInt16 ? 2 : 4));
                Check(ms.All(m => m.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Normal) && m.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord0) && m.bounds.size.magnitude is > .05f and < 8f), $"LOD{l} normals, UVs, bounds");
            }
            var b = lods[0].renderers[0].bounds; var b3 = lods[3].renderers[0].bounds; o.AppendLine($"      body {b.size.z:0.00} long x {b.size.x:0.00} wide (with mirrors) x {b.max.y:0.00} high, ground clearance {b.min.y:0.00} m; mesh data {mem / 1048576f:0.00} MB"); Check((b.size - b3.size).magnitude < .4f, "far silhouette matches the near one");
            var paints = lods.SelectMany(l => l.renderers).SelectMany(r => r.sharedMaterials).Where(m => m.name.EndsWith("_Paint")).Distinct().ToArray(); Check(paints.Length == 1 && paints[0].HasProperty("_BaseColor"), "one paint material the garage can recolour");
            var go = (GameObject)Object.Instantiate(p); int n = Garage.Repaint(go, Color.blue); Check(n == 5 && paints[0].GetColor("_BaseColor") != Color.blue, $"garage repaint changes {n} paint slots and leaves the shared paint alone");
            var cv = go.GetComponent<CarVisuals>(); Check(cv && cv.wheels.All(w => w) && cv.calipers.All(c => c) && cv.lamps.Length == 5, "lamps and calipers wired"); Object.DestroyImmediate(go);
        }
        o.AppendLine(bad == 0 ? "ALL PASS" : $"{bad} FAILED"); string path = Path.GetFullPath(Path.Combine(Application.dataPath, "../../CarDesign/renders_v2/validation.txt")); File.WriteAllText(path, o.ToString()); Debug.Log("[Cars] validation\n" + o); if (bad > 0) throw new System.Exception($"[Cars] {bad} checks failed, see {path}");
    }
}
