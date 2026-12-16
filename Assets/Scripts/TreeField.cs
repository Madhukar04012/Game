using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Draws the trees and rocks planted on the terrains. Unity's own tree drawing spends CPU time on every tree of the map,
// even far out of sight (22 ms per frame with 480,000 trees). Here they sit in 256 m blocks, split into 64 m squares near the car,
// so only blocks in view cost anything. Trunks get colliders only in the squares next to a car: the terrain's own hidden
// ones took about 1.8 KB per tree. The trees come from Resources/Trees0+1.bytes (TreeStore writes them before a build).
[DefaultExecutionOrder(1000)] // after the camera has moved
public class TreeField : MonoBehaviour
{
    public static float Distance = 1000f; // set per tier

    const float Block = 256f, Square = 64f;

    class Kind { public Mesh[] mesh; public Material[][] mats; public bool[] shadow; public float[] height; public float size, reach; public CapsuleCollider trunk; }
    struct Tree { public Vector3 at; public float turn, wide, tall; }
    class Batch { public Kind kind; public Tree[] trees; public Bounds box; public readonly List<(int start, int count, Bounds box)> squares = new(); public Matrix4x4[] m; }

    readonly List<Batch> batches = new();
    readonly Dictionary<(int, int), List<(Batch batch, int start, int count)>> trunks = new(); // by world square
    readonly Dictionary<(int, int), GameObject> solid = new();
    readonly HashSet<(int, int)> needed = new(); readonly List<(int, int)> gone = new();
    readonly Plane[] view = new Plane[6];
    Camera cam;

    public void Init(Terrain[] lands)
    {
        int planted = 0, kept = 0;
        for (int part = 0; part < lands.Length; part++)
        {
            var land = lands[part];
            var data = land.terrainData; var kinds = System.Array.ConvertAll(data.treePrototypes, p => Read(p.prefab)); var all = Load(part); planted += all.Length;
            // Sort by block, then kind, then square, so every batch and every square is one run of the array
            var keys = new long[all.Length]; int blocks = Mathf.CeilToInt(data.size.x / Block), per = (int)(Block / Square);
            for (int i = 0; i < all.Length; i++)
            {
                int x = Mathf.Clamp((int)(all[i].position.x * data.size.x / Square), 0, blocks * per - 1), z = Mathf.Max(0, (int)(all[i].position.z * data.size.z / Square));
                keys[i] = (((long)(z / per) * blocks + x / per) * 100 + all[i].prototypeIndex) * 1000 + z % per * per + x % per;
            }
            System.Array.Sort(keys, all);
            for (int a = 0, b; a < all.Length; a = b)
            {
                for (b = a; b < all.Length && keys[b] / 1000 == keys[a] / 1000;) b++;
                var k = kinds[all[a].prototypeIndex]; if (k == null) continue;
                var batch = new Batch { kind = k, trees = new Tree[b - a] }; kept += b - a;
                for (int i = a; i < b; i++) batch.trees[i - a] = new Tree { at = land.transform.position + Vector3.Scale(all[i].position, data.size), turn = all[i].rotation * Mathf.Rad2Deg, wide = all[i].widthScale, tall = all[i].heightScale };
                for (int s = a, e; s < b; s = e)
                {
                    var box = new Bounds(batch.trees[s - a].at, Vector3.zero);
                    for (e = s; e < b && keys[e] == keys[s]; e++)
                    {
                        var t = batch.trees[e - a]; float r = k.reach * Mathf.Max(t.wide, t.tall);
                        box.Encapsulate(new Bounds(t.at, Vector3.one * r * 2f));
                    }
                    batch.squares.Add((s - a, e - s, box));
                    if (k.trunk)
                    {
                        long block = keys[s] / 100000; int sub = (int)(keys[s] % 1000);
                        var key = ((int)(block % blocks) * per + sub % per, (int)(block / blocks) * per + sub / per + part * (int)(Island.Size / Square)); if (!trunks.TryGetValue(key, out var list)) trunks[key] = list = new(); list.Add((batch, s - a, e - s));
                    }
                    if (s == a) batch.box = box; else batch.box.Encapsulate(box);
                }
                batches.Add(batch);

            }
        }
        Debug.Log($"[trees] {kept} of {planted} in {batches.Count} batches");
    }

    // Test only. A cluster can block the approach before the intended trunk.
    bool ClearRun(Vector3 at)
    {
        var local = at - Island.Origin;
        int x = Mathf.FloorToInt(local.x/Square), z = Mathf.FloorToInt(local.z/Square);
        for (int i=x-1;i<=x+1;i++)
        for (int j=z-1;j<=z+1;j++)
        {
            if (!trunks.TryGetValue((i,j),out var runs)) continue;
            foreach (var (batch,start,count) in runs)
            for (int n=start;n<start+count;n++)
            {
                var d = batch.trees[n].at-at;
                if (d != Vector3.zero && Mathf.Abs(d.x)<3f && d.z>-13f && d.z<1f) return false;
            }
        }
        return true;
    }
    static bool FlatRun(Vector3 at) // dry, level ground for 12 m in front of the tree
    {
        if (at.z < Island.Origin.z + 100f) return false; // the run-up must be on the map
        for (float d = 0f; d <= 12f; d += 2f) { float y = Island.GroundY(at - Vector3.forward * d); if (y < 2f || Mathf.Abs(y - at.y) > 0.4f) return false; }
        return true;
    }
    public static Vector3 AnyTrunk()
    {
        var field = FindAnyObjectByType<TreeField>();
        foreach (var batch in field.batches)
            if (batch.kind.trunk)
                foreach (var t in batch.trees)
                    if (FlatRun(t.at) && field.ClearRun(t.at)) return t.at;
        throw new System.InvalidOperationException("No clear tree test approach");
    }

    static TreeInstance[] Load(int part)
    {
        var file = Resources.Load<TextAsset>("Trees" + part); if (!file) { Debug.LogError($"[trees] Trees{part}.bytes is missing"); return new TreeInstance[0]; }
        using var r = new System.IO.BinaryReader(new System.IO.MemoryStream(file.bytes)); Resources.UnloadAsset(file);
        var all = new TreeInstance[r.ReadInt32()];
        for (int i = 0; i < all.Length; i++)
            all[i] = new TreeInstance { position = new Vector3(r.ReadUInt16(), r.ReadUInt16(), r.ReadUInt16()) / 65535f, prototypeIndex = r.ReadByte(), rotation = r.ReadByte() / 256f * 2f * Mathf.PI, widthScale = Mathf.HalfToFloat(r.ReadUInt16()), heightScale = Mathf.HalfToFloat(r.ReadUInt16()) };
        return all;
    }

    static Kind Read(GameObject prefab)
    {
        var group = prefab ? prefab.GetComponent<LODGroup>() : null; if (!group) { Debug.LogError($"[trees] {prefab} has no LODGroup, it will not be drawn"); return null; }
        var lods = group.GetLODs(); int n = lods.Length;
        var k = new Kind { mesh = new Mesh[n], mats = new Material[n][], shadow = new bool[n], height = new float[n], size = group.size, trunk = prefab.GetComponent<CapsuleCollider>() };
        for (int i = 0; i < n; i++)
        {
            var r = lods[i].renderers[0]; k.mesh[i] = r.GetComponent<MeshFilter>().sharedMesh; k.mats[i] = r.sharedMaterials;
            k.shadow[i] = r.shadowCastingMode != ShadowCastingMode.Off; k.height[i] = lods[i].screenRelativeTransitionHeight;
            var b = k.mesh[i].bounds; k.reach = Mathf.Max(k.reach, b.center.magnitude + b.extents.magnitude);
        }
        return k;
    }

    // Trunks can be hit in every square within 25 m of a car (a car at 350 km/h covers 2 m per physics step)
    void FixedUpdate()
    {
        needed.Clear();
        foreach (var car in CarController.All)
        {
            Vector3 p = car.transform.position - Island.Origin;
            for (int dx = -1; dx <= 1; dx += 2) for (int dz = -1; dz <= 1; dz += 2) needed.Add((Mathf.FloorToInt((p.x + dx * 25f) / Square), Mathf.FloorToInt((p.z + dz * 25f) / Square)));
        }
        gone.Clear(); foreach (var key in solid.Keys) if (!needed.Contains(key)) gone.Add(key);
        foreach (var key in gone) { Destroy(solid[key]); solid.Remove(key); }
        foreach (var key in needed)
        {
            if (solid.ContainsKey(key) || !trunks.TryGetValue(key, out var runs)) continue;
            var go = solid[key] = new GameObject("Trunks"); go.transform.SetParent(transform, false);
            foreach (var (batch, start, count) in runs)
                for (int i = start; i < start + count; i++)
                {
                    var tree = batch.trees[i]; var from = batch.kind.trunk; var c = go.AddComponent<CapsuleCollider>();
                    c.radius = from.radius * tree.wide; c.height = from.height * tree.tall; c.center = tree.at + from.center * tree.tall;
                }
        }
    }

    void LateUpdate()
    {
        if (!cam && !(cam = Camera.main)) return;
        GeometryUtility.CalculateFrustumPlanes(cam, view);
        float shade = GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp ? urp.shadowDistance : 0f;
        for (int i = 0; i < 6; i++) view[i].distance += Mathf.Min(shade, 40f); // trees just outside the picture still throw shadows into it
        Vector3 eye = cam.transform.position; float lens = QualitySettings.lodBias / (2f * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad));
        foreach (var b in batches)
        {
            float near = Mathf.Sqrt(b.box.SqrDistance(eye));
            if (near > Distance) { if (near > Distance + 2f * Block) b.m = null; continue; } // free blocks left behind
            if (!GeometryUtility.TestPlanesAABB(view, b.box)) continue;
            int lod = Lod(b.kind, near, lens); if (lod < 0) continue;
            if (lod == Lod(b.kind, near + b.box.size.magnitude, lens)) { Draw(b, 0, b.trees.Length, b.box, lod, near < shade); continue; }
            foreach (var (start, count, box) in b.squares)
            {
                float d = Mathf.Sqrt(box.SqrDistance(eye)); int l = Lod(b.kind, d, lens);
                if (d <= Distance && l >= 0 && GeometryUtility.TestPlanesAABB(view, box)) Draw(b, start, count, box, l, d < shade);
            }
        }
    }

    static int Lod(Kind k, float d, float lens)
    {
        for (int i = 0; i < k.height.Length; i++) if (k.size * lens > k.height[i] * d) return i;
        return -1;
    }

    static void Draw(Batch b, int start, int count, Bounds box, int lod, bool shade)
    {
        b.m ??= System.Array.ConvertAll(b.trees, t => Matrix4x4.TRS(t.at, Quaternion.Euler(0f, t.turn, 0f), new Vector3(t.wide, t.tall, t.wide)));
        var mesh = b.kind.mesh[lod]; var mats = b.kind.mats[lod];
        for (int s = 0; s < mesh.subMeshCount; s++)
        {
            var rp = new RenderParams(mats[s]) { worldBounds = box, receiveShadows = true, shadowCastingMode = shade && b.kind.shadow[lod] ? ShadowCastingMode.On : ShadowCastingMode.Off };
            for (int i = 0; i < count; i += 1023) Graphics.RenderMeshInstanced(rp, mesh, s, b.m, Mathf.Min(1023, count - i), start + i);
        }
    }
}
