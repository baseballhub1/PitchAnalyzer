using System;
using System.Linq;
using PitchAnalyzer.Core.BallTracking;
using PitchAnalyzer.Unity.Pose;
using UnityEngine;
using UnityEngine.UI;

namespace PitchAnalyzer.Unity
{
    public sealed class BallTrackOverlay : MaskableGraphic
    {
        private BallTrackDocument track;
        private int frame = -1, rotation;
        private bool mirror;
        private bool showPosition = true, showTrail = true;
        public void SetLayers(bool position, bool trail) { showPosition = position; showTrail = trail; SetVerticesDirty(); }
        public void Show(BallTrackDocument value, int number, int clockwise, bool reflected)
        {
            if (track == value && frame == number && rotation == clockwise && mirror == reflected) return;
            track = value; frame = number; rotation = clockwise; mirror = reflected;
            SetVerticesDirty();
        }
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (track == null || frame < 0) return;
            Vector2? previous = null;
            int previousFrame = -2;
            double previousTime = 0;
            foreach (var point in track.frames.Where(f => f.frameNumber <= frame).Reverse().Take(64).Reverse())
            {
                if (!point.x.HasValue || !point.y.HasValue) { previous = null; continue; }
                var oriented = PoseSkeletonRenderer.Orient((float)(point.x.Value/track.width), (float)(point.y.Value/track.height), rotation, mirror);
                var area = rectTransform.rect;
                var current = new Vector2(area.xMin+oriented.x*area.width, area.yMax-oriented.y*area.height);
                var color = point.observation == "Detected" ? Color.green : new Color(1, .6f, 0);
                if (showTrail && previous.HasValue && previousFrame+1 == point.frameNumber && point.timestampSeconds-previousTime <= .1)
                {
                    var side = new Vector2(-(current-previous.Value).y, (current-previous.Value).x).normalized * 1.5f;
                    Quad(mesh, previous.Value-side, previous.Value+side, current+side, current-side, color);
                }
                if (showPosition && point.frameNumber == frame)
                    Quad(mesh, current+new Vector2(-5,-5), current+new Vector2(-5,5), current+new Vector2(5,5), current+new Vector2(5,-5), color);
                previous = current; previousFrame = point.frameNumber; previousTime = point.timestampSeconds;
            }
        }
        private static void Quad(VertexHelper mesh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color color)
        {
            int i = mesh.currentVertCount;
            mesh.AddVert(a,color,Vector2.zero); mesh.AddVert(b,color,Vector2.zero); mesh.AddVert(c,color,Vector2.zero); mesh.AddVert(d,color,Vector2.zero);
            mesh.AddTriangle(i,i+1,i+2); mesh.AddTriangle(i,i+2,i+3);
        }
    }
}
