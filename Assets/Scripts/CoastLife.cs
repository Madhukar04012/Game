using UnityEngine;

// One animated mesh for a local flock, plus a launch circling the outer harbour.
public sealed class CoastLife : MonoBehaviour
{
    const int Count = 14;
    readonly Vector3[] vertices = new Vector3[Count * 18];
    Mesh flock;
    Transform boat, observer;
    Vector3 roost;
    int birds;
    float check;

    public void Init(Transform cameraTransform, Material feather, Material foam)
    {
        observer = cameraTransform;
        flock = new Mesh { name = "Coastal gulls" };
        flock.MarkDynamic();
        flock.vertices = vertices;
        var triangles = new int[Count * 36];
        int[] faces = { 0,1,2, 0,2,3, 0,4,5, 0,5,6, 7,8,1, 7,4,8 };
        for (int i = 0; i < Count; i++)
            for (int k = 0; k < faces.Length; k++)
            {
                triangles[i*36+k] = i*9+faces[k];
                triangles[i*36+18+k] = Count*9+i*9+faces[faces.Length-1-k];
            }
        flock.triangles = triangles;
        gameObject.AddComponent<MeshFilter>().sharedMesh = flock;
        var renderer = gameObject.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = feather;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var hull = new MeshBuilder();
        Landmarks.Boat(hull, Vector3.zero, 0f, false, 1.6f);
        for (int side = -1; side <= 1; side += 2)
            for (int k = 0; k < 6; k++)
                hull.Box(new Vector3(side*(2.3f + 0.69f*k), 0.10f, -4f-2.1f*k),
                    new Vector3(0.65f-k*0.08f,0.08f,2.4f), Quaternion.Euler(0,-side*18,0), foam);
        boat = hull.Build("Harbour launch", transform, false).transform;
        boat.gameObject.isStatic = false;
    }

    public void SetTier(Tier t) => birds = t <= Tier.Low ? 5 : t == Tier.Mid ? 9 : Count;

    void LateUpdate()
    {
        if (!observer || !flock || Time.timeScale == 0) return;
        float t = Time.time;
        float turn = t * 0.043f;
        boat.position = new Vector3(502f+182f*Mathf.Sin(turn), Island.SeaY+0.07f*Mathf.Sin(2*t), -257f+46f*Mathf.Cos(turn));
        boat.rotation = Quaternion.LookRotation(new Vector3(182*Mathf.Cos(turn),0,-46*Mathf.Sin(turn))) *
                        Quaternion.Euler(Mathf.Sin(t*2),0,2*Mathf.Sin(t*1.7f));
        if (t >= check || (observer.position-roost).sqrMagnitude > 400*400)
        {
            check = t+1;
            if ((observer.position-roost).sqrMagnitude > 250*250 || roost == Vector3.zero)
            {
                Vector3 ahead = Vector3.ProjectOnPlane(observer.forward,Vector3.up).normalized;
                roost = observer.position + ahead*112f + Vector3.Cross(Vector3.up,ahead)*34f;
                roost.y = Mathf.Max(observer.position.y,Island.GroundY(roost)) + 30f;
                foreach (var lake in Level.Lakes)
                    if (lake.area.Contains(new Vector2(roost.x,roost.z))) roost.y = Mathf.Max(roost.y,lake.level+23f);
                for (int k=0;k<12;k++)
                {
                    float a = k*Mathf.PI/6;
                    roost.y = Mathf.Max(roost.y,Island.GroundY(roost+new Vector3(Mathf.Sin(a),0,Mathf.Cos(a))*48f)+13f);
                }
            }
        }
        float visibility = 1f - Mathf.SmoothStep(0,1,Mathf.InverseLerp(160,245,Vector3.Distance(observer.position,roost)));
        visibility *= 1f - World.I.DayNight.Darkness;
        for (int i=0;i<Count;i++)
        {
            float a = t*(0.19f+i*0.003f)+i*0.31f;
            Vector3 cross = new(Mathf.Cos(a),0,Mathf.Sin(a)), fwd = new(-cross.z,0,cross.x);
            Vector3 p = roost + cross*(30+14*Mathf.Sin(i*17f)) + Vector3.up*(5*Mathf.Sin(i*2.3f+t*0.54f));
            float flap = Mathf.Sin(t*10+i*3f)*Mathf.Max(0,Mathf.Sin(t*1.35f+i))*0.54f;
            float size = i < birds ? visibility : 0f;
            Vector3 At(float x,float y,float z) => p + size*(cross*x + Vector3.up*(y+x*0.15f) + fwd*z);
            int b=i*9;
            vertices[b]=At(0,0,0.45f);
            for (int s=0;s<2;s++)
            {
                float side=s==0?1:-1;
                vertices[b+1+s*3]=At(side*0.14f,0,-0.18f);
                vertices[b+2+s*3]=At(side*1.09f,flap,-0.31f);
                vertices[b+3+s*3]=At(side*0.49f,0.18f+flap*0.55f,0.16f);
            }
            vertices[b+7]=At(0,0,-0.57f);
            vertices[b+8]=At(0,0.2f,0.24f);
        }
        System.Array.Copy(vertices,0,vertices,Count*9,Count*9);
        flock.vertices=vertices;
        flock.RecalculateNormals();
        flock.bounds=new Bounds(roost,Vector3.one*120);
    }
    void OnDestroy() { if (flock) Destroy(flock); }
}
