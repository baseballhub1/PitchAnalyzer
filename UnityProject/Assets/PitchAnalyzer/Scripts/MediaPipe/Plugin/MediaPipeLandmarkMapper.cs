using System.Collections.Generic;
using Mediapipe.Tasks.Vision.PoseLandmarker;
using PitchAnalyzer.Core.Models;

namespace PitchAnalyzer.Unity.Pose
{
    internal static class MediaPipeLandmarkMapper
    {
        internal static PoseFrame Map(PoseLandmarkerResult result, PoseImageFile frame)
        {
            var image = new List<PoseLandmark>(33);
            var world = new List<PoseLandmark>(33);
            if (result.poseLandmarks != null && result.poseLandmarks.Count > 0)
            {
                var landmarks = result.poseLandmarks[0].landmarks;
                for (int i = 0; i < landmarks.Count && i < 33; i++)
                {
                    var p = landmarks[i];
                    image.Add(Point(i, p.x, p.y, p.z, p.visibility, p.presence));
                }
            }
            if (result.poseWorldLandmarks != null && result.poseWorldLandmarks.Count > 0)
            {
                var landmarks = result.poseWorldLandmarks[0].landmarks;
                for (int i = 0; i < landmarks.Count && i < 33; i++)
                {
                    var p = landmarks[i];
                    world.Add(Point(i, p.x, p.y, p.z, p.visibility, p.presence));
                }
            }
            return PoseFrameConverter.Create(frame.Number, frame.Seconds, image, world);
        }

        private static PoseLandmark Point(int id, float x, float y, float z, float? visibility, float? presence) =>
            new PoseLandmark
            {
                Type = (LandmarkType)id, X = x, Y = y, Z = z,
                Visibility = visibility.HasValue ? visibility.Value : double.NaN,
                Presence = presence
            };
    }
}
