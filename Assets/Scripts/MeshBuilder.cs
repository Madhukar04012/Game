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
                    : windows ? Vector2.zero
                    : Mathf.Abs(n.y) > 0.5f ? new Vector2(center.x + (rot * local).x, center.z + (rot * local).z) // metres; materials set the tiling
                    : new Vector2(sv * Mathf.Abs(Vector3.Dot(v, size)) * 0.5f, local.y + center.y));
            }
            t.Add(b); t.Add(b + 1); t.Add(b + 2); // clockwise seen from outside = front face in Unity
            t.Add(b); t.Add(b + 2); t.Add(b + 3);
        }
        if (collider) colliders.Add((center, size, rot, surface));
    }

    // Flat upward square with 0..1 UVs (lamp light pools).
    public void Patch(Vector3 center, float size, Quaternion rot, Material mat)
    {
        BoxCount++;
        if (!tris.TryGetValue(mat, out var t)) tris[mat] = t = new List<int>();
        int b = verts.Count;
        for (int k = 0; k < 4; k++)
        {
            float x = k < 2 ? -1f : 1f, z = k == 0 || k == 3 ? -1f : 1f;
            verts.Add(center + rot * new Vector3(x, 0f, z) * (size * 0.5f)); normals.Add(rot * Vector3.up); uvs.Add(new Vector2(x * 0.5f + 0.5f, z * 0.5f + 0.5f));
        }
        t.AddRange(new[] { b, b + 1, b + 2, b, b + 2, b + 3 });
    }

    // Upright tapered cylinder standing on "foot" (r0 bottom, r1 top), closed on top.
    public void Cylinder(Vector3 foot, float r0, float r1, float height, int sides, Material mat, bool collider = false)
    {
        BoxCount++;
        if (!tris.TryGetValue(mat, out var t)) tris[mat] = t = new List<int>();
        int b = verts.Count; float slope = (r0 - r1) / height;
        for (int i = 0; i <= sides; i++)
        {
            float a = i * Mathf.PI * 2f / sides; Vector3 o = new(Mathf.Cos(a), 0f, Mathf.Sin(a));
            verts.Add(foot + o * r0); verts.Add(foot + o * r1 + Vector3.up * height); verts.Add(foot + o * r1 + Vector3.up * height);
            normals.Add((o + Vector3.up * slope).normalized); normals.Add((o + Vector3.up * slope).normalized); normals.Add(Vector3.up);
            float u = a * r0; uvs.Add(new Vector2(u, foot.y)); uvs.Add(new Vector2(u, foot.y + height)); uvs.Add(new Vector2(foot.x + o.x * r1, foot.z + o.z * r1));
            if (i == sides) break;
            int k = b + i * 3;
            t.AddRange(new[] { k, k + 1, k + 4, k, k + 4, k + 3 });
            if (i > 0 && i < sides - 1) t.AddRange(new[] { b + 2, k + 5, k + 2 });
        }
        if (collider) colliders.Add((foot + Vector3.up * height * 0.5f, new Vector3(r0 * 1.6f, height, r0 * 1.6f), Quaternion.identity, null));
    }

    // Pitched roof: "foot" is the middle of its underside, ridge along x, closed ends in the wall material.
    public void Gable(Vector3 foot, Vector3 size, Quaternion rot, Material roof, Material ends)
    {
        BoxCount++;
        float w = size.x * 0.5f, d = size.z * 0.5f; Vector3 up = Vector3.up * size.y;
        void Face(Material m, Vector3 n, params Vector3[] p)
        {
            if (!tris.TryGetValue(m, out var t)) tris[m] = t = new List<int>();
            int b = verts.Count; foreach (var v in p) { verts.Add(foot + rot * v); normals.Add(rot * n.normalized); uvs.Add(new Vector2(v.x, v.z)); }
            for (int i = 2; i < p.Length; i++) { t.Add(b); t.Add(b + i - 1); t.Add(b + i); }
        }
        foreach (float s in new[] { 1f, -1f })
        {
            Vector3 a = new(-w * s, 0f, d * s), c = new(w * s, 0f, d * s); var n = new Vector3(0f, d, size.y * s);
            Face(roof, n, c, c - Vector3.forward * d * s + up, a - Vector3.forward * d * s + up, a); Face(roof, -n, a, a - Vector3.forward * d * s + up, c - Vector3.forward * d * s + up, c);
            float x = w * 0.94f * s; Face(ends, new Vector3(s, 0f, 0f), new Vector3(x, 0f, -d * 0.9f * s), new Vector3(x, size.y * 0.95f, 0f), new Vector3(x, 0f, d * 0.9f * s));
        }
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
        mesh.RecalculateTangents();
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
