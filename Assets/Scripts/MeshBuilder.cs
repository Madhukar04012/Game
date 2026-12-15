using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Collects many boxes into ONE mesh (one sub-mesh per material), so a whole city tile or a whole road
// draws in a handful of draw calls. Optional box colliders are added as plain colliders (no renderers).
public class MeshBuilder
{
    readonly List<Vector3> verts = new();
    readonly List<Vector3> normals = new();
    readonly List<Vector2> uvs = new();
    readonly Dictionary<Material, List<int>> tris = new();
    readonly List<(Vector3 c, Vector3 s, Quaternion r, PhysicsMaterial m)> colliders = new();

    static readonly Vector3[] FaceN = { Vector3.up, Vector3.down, Vector3.forward, Vector3.back, Vector3.right, Vector3.left };

    public int BoxCount { get; private set; }

    public void Box(Vector3 center, Vector3 size, Quaternion rot, Material mat, bool collider = false, PhysicsMaterial surface = null, bool windows = false)
    {
        BoxCount++;
        if (!tris.TryGetValue(mat, out var t)) tris[mat] = t = new List<int>();
        Vector3 h = size * 0.5f;
        foreach (Vector3 n in FaceN)
        {
            // Two axes spanning the face
            Vector3 u = Mathf.Abs(n.y) > 0.5f ? Vector3.right : Vector3.up;
            Vector3 v = Vector3.Cross(n, u);
            int b = verts.Count;
            for (int k = 0; k < 4; k++)
            {
                float su = (k == 0 || k == 3) ? -1f : 1f, sv = k < 2 ? -1f : 1f;
                Vector3 local = Vector3.Scale(n + u * su + v * sv, h);
                verts.Add(center + rot * local);
                normals.Add(rot * n);
                // Facades: whole window cells (about 3.5 x 4 m, texture holds 8 x 8). Everything else samples the wall corner.
                uvs.Add(windows && n.y == 0f
                    ? new Vector2((sv + 1f) * 0.5f * Mathf.Max(1, Mathf.Round(Mathf.Abs(Vector3.Dot(v, size)) / 3.5f)), (su + 1f) * 0.5f * Mathf.Max(1, Mathf.Round(size.y / 4f))) / 8f
                    : Vector2.zero);
            }
            t.Add(b); t.Add(b + 1); t.Add(b + 2); // clockwise seen from outside = front face in Unity
            t.Add(b); t.Add(b + 2); t.Add(b + 3);
        }
        if (collider) colliders.Add((center, size, rot, surface));
    }

    // Creates the GameObject. Returns null when nothing was added.
    public GameObject Build(string name, Transform parent, bool castShadows = true)
    {
        if (BoxCount == 0) return null;
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.isStatic = true;

        var mesh = new Mesh { name = name, indexFormat = verts.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
        mesh.SetVertices(verts);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        mesh.subMeshCount = tris.Count;
        var mats = new Material[tris.Count];
        int i = 0;
        foreach (var kv in tris) { mats[i] = kv.Key; mesh.SetTriangles(kv.Value, i, false); i++; }
        mesh.RecalculateBounds();
        mesh.UploadMeshData(true); // free the CPU copy: saves RAM on low-end phones

        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterials = mats;
        r.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;

        foreach (var (c, s, rot, m) in colliders)
        {
            var cgo = new GameObject("Col");
            cgo.transform.SetParent(go.transform, false);
            cgo.transform.SetPositionAndRotation(c, rot);
            var bc = cgo.AddComponent<BoxCollider>();
            bc.size = s;
            bc.sharedMaterial = m;
        }
        return go;
    }

    // Use instead of Destroy(go) so the mesh memory is released too.
    public static void Release(GameObject go)
    {
        if (!go) return;
        var mf = go.GetComponent<MeshFilter>();
        if (mf) Object.Destroy(mf.sharedMesh);
        Object.Destroy(go);
    }
}
