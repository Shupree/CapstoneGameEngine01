using System.Collections.Generic;
using UnityEngine;

// HTML의 100×75 픽셀 좌표계를 그대로 그립니다. 색종이·폭죽마다 Image 오브젝트를 생성하지 않고 하나의 UI 메시를 갱신합니다.
[RequireComponent(typeof(CanvasRenderer))]
public sealed class AllClearCelebrationGraphic : UnityEngine.UI.MaskableGraphic
{
    private struct Paper { public float at, from, distance, rise, height, fall, drag, phase, spin; public int color; public bool ribbon; }
    private sealed class Burst { public float at; public Vector2 center; public int color; public float[] angles, radius, life; }
    private readonly List<Paper> paper = new List<Paper>();
    private readonly List<Burst> bursts = new List<Burst>();
    private readonly Color32[] palette = { new Color32(255,226,131,255), new Color32(255,153,133,255), new Color32(255,242,213,255) };
    private readonly Vector2[] stars = { new Vector2(11,6), new Vector2(49,7), new Vector2(90,12), new Vector2(6,65), new Vector2(71,69), new Vector2(94,60) };
    private readonly Vector2[] areas = { new Vector2(78,20), new Vector2(29,66), new Vector2(91,28), new Vector2(55,6), new Vector2(73,65), new Vector2(7,7), new Vector2(89,66) };
    private System.Random random;
    private float time, nextBurst;
    private int areaIndex;
    private float Range(float min, float max) => min + (float)random.NextDouble() * (max - min);

    // 전역 Unity Random을 소비하지 않아 미니게임·엄마 이벤트의 추첨에 영향을 주지 않습니다.
    public void Restart()
    {
        random = new System.Random();
        time = 0; nextBurst = 1.75f; areaIndex = 0; paper.Clear(); bursts.Clear();
        for (int side = 0; side < 2; side++) for (int i = 0; i < 22; i++)
        {
            float from = side == 0 ? 0 : 99;
            paper.Add(new Paper { at = (side == 0 ? 0.25f : 0.42f) + Range(0,0.22f), from = from,
                distance = 2 + (i + Range(0,1)) * 96 / 22 - from, rise = Range(1.05f,1.45f), height = Range(24,53),
                fall = Range(10,17), drag = Range(0.7f,1.05f), phase = Range(0,Mathf.PI*2), spin = Range(3,6), color = i%3, ribbon = i%6==0 });
        }
        SetVerticesDirty();
    }

    public bool Advance(float elapsed)
    {
        time = elapsed;
        bool popped = false;
        if (random != null && time >= nextBurst)
        {
            var b = new Burst { at = time, center = areas[areaIndex % areas.Length] + new Vector2(Range(-1,1),Range(-1,1)), color = areaIndex % 3,
                angles = new float[7], radius = new float[7], life = new float[7] };
            float rotation = Range(0,Mathf.PI*2);
            for (int i = 0; i < 7; i++) { b.angles[i] = rotation + i*Mathf.PI*2/7; b.radius[i] = Range(4,7); b.life[i] = Range(0.57f,0.82f); }
            bursts.Add(b); areaIndex++; nextBurst = time + Range(1.1f,1.65f); popped = true;
        }
        bursts.RemoveAll(b => time - b.at >= 0.85f);
        SetVerticesDirty();
        return popped;
    }

    protected override void OnPopulateMesh(UnityEngine.UI.VertexHelper mesh)
    {
        mesh.Clear();
        for (int i = 0; i < stars.Length; i++)
        {
            float glow = Mathf.Sin(time*2 + i*2.1f);
            if (glow > 0.05f) Dot(mesh, stars[i].x,stars[i].y,1,1,0);
            if (glow > 0.94f) { Dot(mesh,stars[i].x-1,stars[i].y,3,1,0); Dot(mesh,stars[i].x,stars[i].y-1,1,3,0); }
        }
        foreach (var p in paper)
        {
            float age = time - p.at;
            if (age < 0 || age > 10) continue;
            float u = Mathf.Min(1,age/p.rise), descent = Mathf.Max(0,age-p.rise);
            float spread = 1-Mathf.Exp(-p.drag*age), turn = age*p.spin+p.phase;
            float x = p.from+p.distance*spread+2*spread*Mathf.Sin(turn);
            float y = 56-p.height*(2*u-u*u)+p.fall*(descent-(1-Mathf.Exp(-2*descent))/2);
            Dot(mesh,x,y,Mathf.Cos(turn)>0.15f?2:1,1,p.color);
            if (p.ribbon) Dot(mesh,x+Mathf.Sin(turn),y+1,1,1,p.color);
        }
        for (int side = 0; side < 2; side++)
        {
            float age = time-(side==0?0.25f:0.42f);
            if (age < 0 || age > 0.24f) continue;
            for (int k = 0; k < 4; k++) { float a=-1.45f+k*0.46f,r=1+age*22; Dot(mesh,(side==0?0:99)+(side==0?1:-1)*r*Mathf.Cos(a),56+r*Mathf.Sin(a),1,1,0); }
        }
        foreach (var b in bursts)
        {
            float age = time-b.at;
            if (age < 0.1f) { Dot(mesh,b.center.x-1,b.center.y,3,1,b.color); Dot(mesh,b.center.x,b.center.y-1,1,3,b.color); }
            for (int i = 0; i < 7; i++) if (age <= b.life[i])
            { float r=b.radius[i]*(1-Mathf.Exp(-3.5f*age)); Dot(mesh,b.center.x+Mathf.Cos(b.angles[i])*r,b.center.y+Mathf.Sin(b.angles[i])*r+3*age*age,1,1,b.color); }
        }
    }

    // 좌상단 원점인 HTML 좌표를 RectTransform으로 변환하고 정수로 반올림해 픽셀 경계를 유지합니다.
    private void Dot(UnityEngine.UI.VertexHelper mesh, float x, float y, int w, int h, int paletteIndex)
    {
        var rect = rectTransform.rect;
        x = Mathf.Round(x); y = Mathf.Round(y);
        float left = rect.xMin+x, top = rect.yMax-y;
        int first = mesh.currentVertCount;
        var c = palette[paletteIndex];
        mesh.AddVert(new Vector3(left,top-h),c,Vector2.zero); mesh.AddVert(new Vector3(left,top),c,Vector2.zero);
        mesh.AddVert(new Vector3(left+w,top),c,Vector2.zero); mesh.AddVert(new Vector3(left+w,top-h),c,Vector2.zero);
        mesh.AddTriangle(first,first+1,first+2); mesh.AddTriangle(first+2,first+3,first);
    }
}
