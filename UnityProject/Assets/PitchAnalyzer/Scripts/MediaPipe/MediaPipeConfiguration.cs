using System;
using PitchAnalyzer.Core.Models;

namespace PitchAnalyzer.Unity.Pose
{
    public enum PoseModel { Full, Lite, Heavy }
    public enum PoseMode { Image, Video }

    public sealed class MediaPipeConfiguration
    {
        public PoseModel Model { get; set; } = PoseModel.Full;
        public PoseMode Mode { get; set; } = PoseMode.Image;
        public float Confidence { get; set; } = .5f;
        public ThrowingHand ThrowingHand { get; set; } = ThrowingHand.Right;
        public int Rotation { get; set; }
        public bool Mirror { get; set; }
        public (double left, double top, double right, double bottom)? AnalysisRegion { get; set; }

        internal void Validate()
        {
            if (!(Confidence >= 0 && Confidence <= 1) || Rotation < 0 || Rotation >= 360 || Rotation % 90 != 0 ||
                (ThrowingHand != ThrowingHand.Right && ThrowingHand != ThrowingHand.Left))
                throw new ArgumentException("잘못된 신뢰도, 방향 또는 투구 손 설정입니다.");
        }
    }

    public readonly struct PoseImageFile
    {
        public PoseImageFile(string path, int number, double seconds)
        { Path = path; Number = number; Seconds = seconds; }
        public string Path { get; }
        public int Number { get; }
        public double Seconds { get; }
    }
}
