using System;
using PitchAnalyzer.Core.Models;
using UnityEngine;

namespace PitchAnalyzer.Unity.Pose
{
    public sealed class PoseSkeletonRenderer : IDisposable
    {
        private readonly PoseLandmark[] points = new PoseLandmark[33];
        private readonly Vector2[] coordinates = new Vector2[33];

        private Material previewMaterial;
        private RenderTexture orientedPreview;
        private Texture2D previousSource;
        private uint previousUpdate;
        private int previousRotation;
        private bool previousMirror;

        public static Vector2 Orient(float x, float y, int rotation, bool mirror)
        {
            Vector2 p = rotation switch
            {
                90 => new Vector2(1 - y, x), 180 => new Vector2(1 - x, 1 - y),
                270 => new Vector2(y, 1 - x), _ => new Vector2(x, y)
            };
            return mirror ? new Vector2(1 - p.x, p.y) : p;
        }

        public static Rect Fit(Rect area, int width, int height, int rotation)
        {
            if (rotation == 90 || rotation == 270) (width, height) = (height, width);
            float size = Mathf.Min(area.width / width, area.height / height);
            var dimensions = new Vector2(width * size, height * size);
            return new Rect(area.center - dimensions / 2, dimensions);
        }

        public void Draw(Rect area, Texture2D texture, PoseFrame frame, MediaPipeConfiguration settings,
            bool show, bool numbers)
        {
            if (!texture || Event.current.type != EventType.Repaint) return;
            Rect fit = Fit(area, texture.width, texture.height, settings.Rotation);
            GUI.BeginGroup(fit);
            var cover = new Rect(0, 0, fit.width, fit.height);
            GUI.DrawTexture(cover, Preview(texture, settings), ScaleMode.StretchToFill);
            if (show && frame != null)
            {
                Array.Clear(points, 0, points.Length);
                foreach (var point in frame.ImageLandmarks)
                {
                    int id = point.Number;
                    if (id < 0 || id >= 33 || !LandmarkRenderer.InImage(point)) continue;
                    points[id] = point;
                    var p = Orient((float)point.X, (float)point.Y, settings.Rotation, settings.Mirror);
                    coordinates[id] = new Vector2(p.x * cover.width, p.y * cover.height);
                }
                foreach (var edge in PoseConnectionMap.Edges)
                {
                    if (points[edge.a] == null || points[edge.b] == null) continue;
                    var color = LandmarkRenderer.IsLow(points[edge.a], settings.Confidence) ||
                        LandmarkRenderer.IsLow(points[edge.b], settings.Confidence) ? LandmarkRenderer.Low :
                        Color.Lerp(LandmarkRenderer.Side(edge.a), LandmarkRenderer.Side(edge.b), .5f);
                    LandmarkRenderer.Line(coordinates[edge.a], coordinates[edge.b], color);
                }
                for (int i = 0; i < points.Length; i++)
                    if (points[i] != null) LandmarkRenderer.Point(coordinates[i], points[i], settings.Confidence, numbers);
            }
            GUI.EndGroup();
        }

        private Texture Preview(Texture2D source, MediaPipeConfiguration settings)
        {
            if (settings.Rotation == 0 && !settings.Mirror) return source;

            bool swapped = settings.Rotation == 90 || settings.Rotation == 270;
            int width = swapped ? source.height : source.width;
            int height = swapped ? source.width : source.height;
            if (!orientedPreview || orientedPreview.width != width || orientedPreview.height != height)
            {
                DestroyPreview();
                orientedPreview = new RenderTexture(width, height, 0) { name = "Oriented pose preview" };
            }

            if (previousSource != source || previousUpdate != source.updateCount ||
                previousRotation != settings.Rotation || previousMirror != settings.Mirror)
            {
                if (!previewMaterial)
                    previewMaterial = new Material(Resources.Load<Shader>("PosePreview"));
                previewMaterial.SetInt("_QuarterTurns", settings.Rotation / 90);
                previewMaterial.SetInt("_Mirror", settings.Mirror ? 1 : 0);
                Graphics.Blit(source, orientedPreview, previewMaterial);
                previousSource = source;
                previousUpdate = source.updateCount;
                previousRotation = settings.Rotation;
                previousMirror = settings.Mirror;
            }
            return orientedPreview;
        }

        public void Dispose()
        {
            DestroyPreview();
            if (previewMaterial) UnityEngine.Object.Destroy(previewMaterial);
        }

        private void DestroyPreview()
        {
            previousSource = null;
            if (!orientedPreview) return;
            orientedPreview.Release();
            UnityEngine.Object.Destroy(orientedPreview);
            orientedPreview = null;
        }
    }
}
