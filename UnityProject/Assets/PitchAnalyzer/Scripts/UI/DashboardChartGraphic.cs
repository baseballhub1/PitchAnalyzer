using System.Linq;
using PitchAnalyzer.Core.Dashboard;
using UnityEngine;
using UnityEngine.UI;

namespace PitchAnalyzer.Unity
{
    public sealed class DashboardChartGraphic : MaskableGraphic
    {
        private DashboardChart chart;
        public void Bind(DashboardChart value) { chart = value; SetVerticesDirty(); }
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear(); if (chart == null) return;
            var valid = chart.series.SelectMany(s => s.points).Where(p => p.y.HasValue).ToArray();
            if (valid.Length == 0) return;
            double x0 = valid.Min(p => p.x), x1 = valid.Max(p => p.x), y0 = valid.Min(p => p.y.Value), y1 = valid.Max(p => p.y.Value);
            if (chart.kind == "bar") { y0 = System.Math.Min(0,y0); y1 = System.Math.Max(0,y1); x0 -= .5; x1 += .5; }
            if (x1 == x0) { x0 -= .5; x1 += .5; } if (y1 == y0) { y0 -= 1; y1 += 1; }
            var r = rectTransform.rect;
            Vector2 Map(double x, double y) => new Vector2(r.xMin + 12 + (float)((x-x0)/(x1-x0))*(r.width-24), r.yMin + 12 + (float)((y-y0)/(y1-y0))*(r.height-24));
            foreach (var s in chart.series)
            {
                Vector2? previous = null; bool estimated = false;
                var ink = s.slot == "A" ? new Color(.28f,.87f,.76f) : new Color(1,.71f,.42f);
                foreach (var p in s.points)
                {
                    if (!p.y.HasValue) { previous = null; continue; }
                    var current = Map(p.x,p.y.Value); bool interp = p.state == "Interpolated";
                    if (chart.kind == "bar")
                    { var bottom = Map(p.x,0); Quad(mesh,new Vector2(current.x-18,bottom.y),new Vector2(current.x-18,current.y),new Vector2(current.x+18,current.y),new Vector2(current.x+18,bottom.y),ink); }
                    else
                    {
                        if (previous.HasValue && !p.breakBefore && chart.kind != "scatter")
                        {
                            if (interp || estimated) for (int n=0;n<8;n+=2) Line(mesh,Vector2.Lerp(previous.Value,current,n/8f),Vector2.Lerp(previous.Value,current,(n+1)/8f),ink);
                            else Line(mesh,previous.Value,current,ink);
                        }
                        float size = chart.kind == "scatter" ? 6 : 2;
                        var dot = interp ? new Color(ink.r,ink.g,ink.b,.4f) : ink;
                        Quad(mesh,current+new Vector2(-size,-size),current+new Vector2(-size,size),current+new Vector2(size,size),current+new Vector2(size,-size),dot);
                    }
                    previous = current; estimated = interp;
                }
            }
        }
        private static void Line(VertexHelper m,Vector2 a,Vector2 b,Color c)
        { var side = new Vector2(-(b-a).y,(b-a).x).normalized*1.5f; Quad(m,a-side,a+side,b+side,b-side,c); }
        private static void Quad(VertexHelper m,Vector2 a,Vector2 b,Vector2 c,Vector2 d,Color color)
        {int n=m.currentVertCount;m.AddVert(a,color,Vector2.zero);m.AddVert(b,color,Vector2.zero);m.AddVert(c,color,Vector2.zero);m.AddVert(d,color,Vector2.zero);m.AddTriangle(n,n+1,n+2);m.AddTriangle(n,n+2,n+3);}
    }
}
