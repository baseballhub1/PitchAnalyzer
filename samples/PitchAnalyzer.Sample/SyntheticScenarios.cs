using PitchAnalyzer.Core.Models;

namespace PitchAnalyzer.Sample;

public static class SyntheticScenarios
{
    public static readonly string[] Names = { "right", "left", "slide-step", "missing-joints", "spike",
        "low-fps", "different-fps", "cropped-start", "cropped-end", "cropped-body", "non-pitch", "tracking-switch" };

    public static async Task<PoseVideo> Create(string name)
    {
        if (!Names.Contains(name)) throw new ArgumentException("Unknown synthetic scenario: " + name);
        var clip = await new JsonPoseProvider().LoadAsync(Path.Combine(AppContext.BaseDirectory,
            name == "left" ? "video_b_landmarks.json" : "video_a_landmarks.json"));
        clip.Source = PoseDataSource.Synthetic;
        switch (name)
        {
            case "slide-step":
                // A low lift and body translation, not a conventional high knee peak.
                foreach (var f in clip.Frames.Where(f => f.FrameNumber is >= 3 and <= 11))
                {
                    foreach (var p in f.ImageLandmarks)
                    {
                        if (p.Type == LandmarkType.LeftKnee) p.Y = .63 + (p.Y - .63) * .12;
                        if (p.Type == LandmarkType.LeftAnkle) p.Y = .85 + (p.Y - .85) * .12;
                    }
                }
                break;
            case "missing-joints":
                foreach (var f in clip.Frames) f.ImageLandmarks.RemoveAll(p => p.Type == LandmarkType.RightWrist);
                break;
            case "spike":
                var spike = clip.Frames[8].ImageLandmarks.Single(p => p.Type == LandmarkType.LeftKnee);
                spike.Y = .02;
                break;
            case "low-fps":
                // Preserve original numbering and time. Removed samples must not become consecutive evidence.
                clip.Frames = clip.Frames.Where(f => f.FrameNumber % 3 == 0).ToList();
                clip.Metadata.Fps /= 3;
                break;
            case "different-fps":
                // Resample the same motion to 40 FPS, preserving its physical duration.
                var original = clip.Frames;
                var resampled = new List<PoseFrame>();
                for (int i = 0; i < original.Count - 1; i++)
                {
                    var a = original[i]; var b = original[i + 1];
                    resampled.Add(new PoseFrame { FrameNumber = 2 * i, TimestampSeconds = a.TimestampSeconds, ImageLandmarks = a.ImageLandmarks });
                    resampled.Add(new PoseFrame { FrameNumber = 2 * i + 1, TimestampSeconds = (a.TimestampSeconds + b.TimestampSeconds) / 2,
                        ImageLandmarks = a.ImageLandmarks.Select(p =>
                        {
                            var q = b.ImageLandmarks.Single(v => v.Type == p.Type);
                            return new PoseLandmark { Type = p.Type, X = (p.X + q.X) / 2, Y = (p.Y + q.Y) / 2,
                                Visibility = Math.Min(p.Visibility, q.Visibility), Presence = p.Presence, Z = (p.Z + q.Z) / 2 };
                        }).ToList() });
                }
                resampled.Add(new PoseFrame { FrameNumber = 2 * (original.Count - 1), TimestampSeconds = original[^1].TimestampSeconds, ImageLandmarks = original[^1].ImageLandmarks });
                clip.Frames = resampled; clip.Metadata.Fps = 40;
                break;
            case "cropped-start": clip.Frames.RemoveAll(f => f.FrameNumber < 9); break;
            case "cropped-end": clip.Frames.RemoveAll(f => f.FrameNumber > 16); break;
            case "cropped-body":
                foreach (var f in clip.Frames) f.ImageLandmarks.RemoveAll(p => p.Type == LandmarkType.Nose || (int)p.Type >= 27);
                break;
            case "non-pitch":
                var pose = clip.Frames[0].ImageLandmarks;
                foreach (var f in clip.Frames) f.ImageLandmarks = pose;
                break;
            case "tracking-switch":
                foreach (var f in clip.Frames.Where(f => f.FrameNumber >= 10))
                    foreach (var p in f.ImageLandmarks) p.X += .55;
                break;
        }
        return clip;
    }
}
