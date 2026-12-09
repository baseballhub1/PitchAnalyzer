using System;
using System.Collections.Generic;

namespace PitchAnalyzer.Core.Models
{
    public sealed class PoseFrame
    {
        public int FrameNumber { get; set; }
        public double? TimestampSeconds { get; set; }
        public double CameraOffsetX { get; set; }
        public double CameraOffsetY { get; set; }
        public List<PoseLandmark> ImageLandmarks { get; set; } = new List<PoseLandmark>();
        public List<PoseLandmark> WorldLandmarks { get; set; } = new List<PoseLandmark>();
    }

    public enum PoseDataSource { Unspecified, Synthetic, MediaPipe }

    public sealed class PoseVideo
    {
        public VideoMetadata Metadata { get; set; } = new VideoMetadata();
        public PoseDataSource Source { get; set; }
        public List<PoseFrame> Frames { get; set; } = new List<PoseFrame>();
    }
}
