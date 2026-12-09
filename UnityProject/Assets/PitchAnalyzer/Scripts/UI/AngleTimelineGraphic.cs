using System.Collections.Generic;
using PitchAnalyzer.Core.Models;
using PitchAnalyzer.Core.Presentation;
using UnityEngine;
using UnityEngine.UI;

namespace PitchAnalyzer.Unity
{
    public sealed class AngleTimelineGraphic : MaskableGraphic
    {
        private ComparisonViewModel model;
        public void SetData(ComparisonViewModel value) { model = value; SetVerticesDirty(); }
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (model == null) return;
            Plot(mesh, model.AnglesA, true, new Color(0, .9f, .8f));
            Plot(mesh, model.AnglesA, false, Color.yellow);
            Plot(mesh, model.AnglesB, true, new Color(.3f, .6f, 1));
            Plot(mesh, model.AnglesB, false, new Color(1, .5f, .1f));
        }
        private void Plot(VertexHelper mesh, IReadOnlyList<AngleSample> samples, bool elbow, Color color)
        {
            if (samples.Count < 2 || !samples[0].TimestampSeconds.HasValue || !samples[samples.Count - 1].TimestampSeconds.HasValue) return;
            double start = samples[0].TimestampSeconds.Value;
            double span = samples[samples.Count - 1].TimestampSeconds.Value - start;
            if (span <= 0) return;
            var rect = rectTransform.rect;
            Vector2? previous = null;
            for (int i = 0; i < samples.Count; i++)
            {
                var s = samples[i]; var v = elbow ? s.Elbow : s.Knee;
                if (!v.Success || !s.TimestampSeconds.HasValue) { previous = null; continue; }
                var current = new Vector2(rect.xMin + (float)((s.TimestampSeconds.Value - start) / span) * rect.width,
                    rect.yMin + (float)(v.Value.Value / 180) * rect.height);
                if (i > 0 && (s.FrameNumber != samples[i - 1].FrameNumber + 1 ||
                    !samples[i - 1].TimestampSeconds.HasValue || s.TimestampSeconds <= samples[i - 1].TimestampSeconds ||
                    s.TimestampSeconds - samples[i - 1].TimestampSeconds > .15)) previous = null;
                if (previous.HasValue)
                {
                    var normal = new Vector2(-(current - previous.Value).y, (current - previous.Value).x).normalized * 1.5f;
                    int offset = mesh.currentVertCount;
                    mesh.AddVert(previous.Value - normal, color, Vector2.zero); mesh.AddVert(previous.Value + normal, color, Vector2.zero);
                    mesh.AddVert(current + normal, color, Vector2.zero); mesh.AddVert(current - normal, color, Vector2.zero);
                    mesh.AddTriangle(offset, offset + 1, offset + 2); mesh.AddTriangle(offset, offset + 2, offset + 3);
                }
                previous = current;
            }
        }
    }
}
