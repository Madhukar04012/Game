using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEditor;

// Shared by fresh bakes and the non-destructive repair of the existing Northland bake.
public static class RoadClearance
{
    public static void Align(Road[] roads)
    {
        foreach (var road in roads)
        {
            // Southern exits cross the flat harbour deck. Blend back into their natural grade.
            void Fit(List<Vector3> points)
            {
                for (int i = 0; i < points.Count; i++)
                {
                    var p = points[i];
                    if (p.x < -15 || p.x > 1015 || p.z > 0 || p.z < -250) continue;
                    p.y = Mathf.Clamp(p.y, 0, Mathf.Max(0,-160-p.z)*0.13f);
                    points[i] = p;
                }
                // SH12 curls back across its own start. Match the crossing for both directions.
                if (road.name != "State Highway 12") return;
                for (int i = 0; i < points.Count; i++)
                {
                    var p = points[i];
                    float d = Vector2.Distance(new Vector2(p.x,p.z),new Vector2(-305,9549));
                    // A grade envelope avoids a steep smoothstep on the uphill approach.
                    if (d < 200) {
                        float rise = Mathf.Max(0,d-18)*0.135f;
                        p.y = Mathf.Clamp(p.y,44f-rise,44f+rise);
                        points[i] = p;
                    }
                }
                // Limit each adjacent pair in both directions, including previously baked grades.
                for (int sign=-1; sign<=1; sign+=2)
                for (int i=sign>0?1:points.Count-2; i>=0 && i<points.Count; i+=sign)
                {
                    var p=points[i]; var prev=points[i-sign];
                    float run=new Vector2(p.x-prev.x,p.z-prev.z).magnitude;
                    p.y=Mathf.Min(p.y,prev.y+0.145f*run);
                    points[i]=p;
                }
            }
            Fit(road.path); Fit(road.coarse);
        }
    }

    public static void Clear(float[,] heights, Road[] roads)
    {
        const float step = NzMap.Step;
        for (int j=0; j<NzMap.H; j++)
        for (int i=0; i<NzMap.W; i++)
        {
            float z = Island.Origin.z + j*step, x = Island.Origin.x + i*step;
            if (z < -230 || z > 0 || x < -80 || x > 1080) continue;
            float margin = Mathf.Max(-160-z, Mathf.Max(-15-x,x-1015));
            heights[j,i] = Mathf.Min(heights[j,i],-0.15f + Mathf.Max(0,margin)*0.15f);
        }
        // Clear all four terrain corners under each lane, including bends and bridge approaches.
        foreach (var road in roads)
        for (int k=0; k<road.path.Count-1; k++)
        {
            var a = road.path[k]; var b = road.path[k+1];
            var side = Vector3.Cross(Vector3.up,b-a).normalized;
            int count = Mathf.Max(1,Mathf.CeilToInt(Vector3.Distance(a,b)/2));
            for (int t=0; t<=count; t++)
            for (int l=-6; l<=6; l++)
            {
                var p = Vector3.Lerp(a,b,(float)t/count)+side*(road.width*l/12f);
                int i=Mathf.FloorToInt((p.x-Island.Origin.x)/step), j=Mathf.FloorToInt((p.z-Island.Origin.z)/step);
                if (i<0 || j<0 || i+1>=NzMap.W || j+1>=NzMap.H) continue;
                for (int z=j; z<=j+1; z++)
                for (int x=i; x<=i+1; x++)
                    heights[z,x]=Mathf.Min(heights[z,x],p.y-0.12f);
            }
        }
    }

    public static void RepairAndBuild()
    {
        const string file = "Assets/Resources/World.bytes";
        WorldFile.Load(File.ReadAllBytes(file),out var roads,out var lakes,out var spots,out var trap);
        Align(roads);
        const int n = NzMap.W;
        var h = new float[NzMap.H,n];
        var data = new TerrainData[2];
        for (int part=0;part<2;part++)
        {
            data[part]=AssetDatabase.LoadAssetAtPath<TerrainData>($"Assets/World/Island{part}.asset");
            var src=data[part].GetHeights(0,0,n,n);
            for (int j=0;j<n;j++) for(int i=0;i<n;i++)
                h[j+part*(n-1),i]=Mathf.Lerp(Island.MinY,Island.MaxY,src[j,i]);
        }
        Clear(h,roads);
        for (int part=0;part<2;part++)
        {
            var dst=data[part].GetHeights(0,0,n,n);
            int changed=0;
            for (int j=0;j<n;j++) for(int i=0;i<n;i++)
            {
                var v=Mathf.InverseLerp(Island.MinY,Island.MaxY,h[j+part*(n-1),i]);
                if (Mathf.Abs(dst[j,i]-v)>0.00001f) { dst[j,i]=v; changed++; }
            }
            data[part].SetHeights(0,0,dst);
            EditorUtility.SetDirty(data[part]);
            Debug.Log($"[Repair] {part} changed {changed} samples");
        }
        WorldFile.Save(file,roads,lakes,spots,trap);
        AssetDatabase.ImportAsset(file);
        AssetDatabase.SaveAssets();
        ApexBuild.BuildWindows();
    }
}
