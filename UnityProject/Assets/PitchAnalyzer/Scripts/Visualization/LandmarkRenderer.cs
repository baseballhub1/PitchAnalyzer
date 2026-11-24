using System;
using PitchAnalyzer.Core.Models;
using UnityEngine;

namespace PitchAnalyzer.Unity.Pose
{
    internal static class LandmarkRenderer
    {
        public static bool IsLow(PoseLandmark p, float threshold) =>
            double.IsNaN(p.Visibility) || p.Visibility < threshold || p.Visibility > 1 ||
            (p.Presence.HasValue && (double.IsNaN(p.Presence.Value) || p.Presence.Value < threshold || p.Presence.Value > 1));

        public static bool InImage(PoseLandmark p) => p.X >= 0 && p.X <= 1 && p.Y >= 0 && p.Y <= 1;
        public static Color Side(int id) => id == 0 ? Color.white : PoseConnectionMap.IsLeft(id)
            ? new Color(.25f, .86f, 1) : new Color(1, .42f, .65f);
        public static readonly Color Low = new Color(1, .75f, .3f);

        public static void Point(Vector2 point, PoseLandmark landmark, float threshold, bool number)
        {
            var color = GUI.color;
            GUI.color = IsLow(landmark, threshold) ? Low : Side(landmark.Number);
            GUI.DrawTexture(new Rect(point.x - 3, point.y - 3, 6, 6), Texture2D.whiteTexture);
            if (number) GUI.Label(new Rect(point.x + 4, point.y - 13, 28, 19), landmark.Number.ToString());
            GUI.color = color;
        }

        public static void Line(Vector2 a, Vector2 b, Color tint)
        {
            var prior = GUI.matrix;
            var color = GUI.color;
            var delta = b - a;
            GUI.color = tint;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg, a);
            GUI.DrawTexture(new Rect(a.x, a.y - 1, delta.magnitude, 2), Texture2D.whiteTexture);
            GUI.matrix = prior;
            GUI.color = color;
        }
    }
}
