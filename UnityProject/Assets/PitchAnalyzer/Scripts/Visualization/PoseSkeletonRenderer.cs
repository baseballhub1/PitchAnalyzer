using System;
using PitchAnalyzer.Core.Models;
using UnityEngine;

namespace PitchAnalyzer.Unity.Pose
{
    public sealed class PoseSkeletonRenderer
    {
        private readonly PoseLandmark[] points = new PoseLandmark[33];
        private readonly Vector2[] coordinates = new Vector2[33];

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
            DrawImage(texture, cover, settings);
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

        private static void DrawImage(Texture texture, Rect rect, MediaPipeConfiguration settings)
        {
            var previous = GUI.matrix;
            var c = (Vector3)rect.center;
            var rotation = Matrix4x4.Rotate(Quaternion.Euler(0, 0, settings.Rotation));
            var mirror = Matrix4x4.Scale(new Vector3(settings.Mirror ? -1 : 1, 1, 1));
            GUI.matrix = previous * Matrix4x4.Translate(c) * mirror * rotation * Matrix4x4.Translate(-c);
            if (settings.Rotation == 90 || settings.Rotation == 270)
                rect = new Rect(rect.center - new Vector2(rect.height, rect.width) / 2, new Vector2(rect.height, rect.width));
            GUI.DrawTexture(rect, texture, ScaleMode.StretchToFill);
            GUI.matrix = previous;
        }
    }
}
