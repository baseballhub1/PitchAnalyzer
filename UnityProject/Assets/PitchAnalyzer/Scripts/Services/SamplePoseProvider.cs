using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using PitchAnalyzer.Core.Interfaces;
using PitchAnalyzer.Core.Models;
using UnityEngine;

namespace PitchAnalyzer.Unity
{
    public sealed class SamplePoseProvider : IPoseProvider
    {
        public const string SampleA = "Samples/video_a_landmarks";
        public const string SampleB = "Samples/video_b_landmarks";

        public Task<PoseVideo> LoadAsync(string input, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var asset = Resources.Load<TextAsset>(input);
            if (asset == null) throw new FileNotFoundException("가상 데이터 파일이 없습니다. sync-core.ps1을 실행하세요.", input);
            return Task.FromResult(Parse(asset.text, cancellationToken));
        }

        public static PoseVideo Parse(string json, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(json)) throw new InvalidDataException("가상 데이터 파일이 비어 있습니다.");
            VideoDto dto;
            try { dto = JsonUtility.FromJson<VideoDto>(json); }
            catch (ArgumentException ex) { throw new InvalidDataException("가상 데이터 JSON 형식이 잘못되었습니다.", ex); }

            if (dto == null || dto.source != (int)PoseDataSource.Synthetic || dto.metadata == null ||
                dto.frames == null || dto.frames.Length == 0)
                throw new InvalidDataException("가상 데이터 출처, 메타데이터 또는 프레임이 누락되었습니다.");

            var metadata = dto.metadata;
            if (metadata.width <= 0 || metadata.height <= 0 ||
                (metadata.throwingHand != (int)ThrowingHand.Right && metadata.throwingHand != (int)ThrowingHand.Left) ||
                !Finite(metadata.captureSecondsPerPlaybackSecond) || metadata.captureSecondsPerPlaybackSecond <= 0)
                throw new InvalidDataException("가상 데이터의 영상 크기, 투구 손 또는 시간 보정값이 잘못되었습니다.");

            var video = new PoseVideo
            {
                Source = PoseDataSource.Synthetic,
                Metadata = new VideoMetadata
                {
                    Fps = metadata.fps,
                    ConstantFrameRateConfirmed = metadata.constantFrameRateConfirmed,
                    Width = metadata.width,
                    Height = metadata.height,
                    DurationSeconds = Optional(metadata.durationSeconds),
                    CaptureSecondsPerPlaybackSecond = metadata.captureSecondsPerPlaybackSecond,
                    ThrowingHand = (ThrowingHand)metadata.throwingHand,
                    ClockwiseRotationToUprightDegrees = metadata.clockwiseRotationToUprightDegrees,
                    HorizontallyMirroredAfterRotation = metadata.horizontallyMirroredAfterRotation,
                    CameraSetupId = metadata.cameraSetupId,
                    StandingReferenceFrame = metadata.standingReferenceFrame >= 0 ? metadata.standingReferenceFrame : (int?)null
                }
            };

            foreach (var frame in dto.frames)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (frame == null || frame.frameNumber < 0)
                    throw new InvalidDataException("가상 데이터의 프레임 번호가 누락되었거나 잘못되었습니다.");
                video.Frames.Add(new PoseFrame
                {
                    FrameNumber = frame.frameNumber,
                    TimestampSeconds = Optional(frame.timestampSeconds),
                    ImageLandmarks = Landmarks(frame.imageLandmarks),
                    WorldLandmarks = Landmarks(frame.worldLandmarks)
                });
            }
            return video;
        }

        private static List<PoseLandmark> Landmarks(LandmarkDto[] input)
        {
            var output = new List<PoseLandmark>();
            if (input == null) return output;
            foreach (var point in input)
            {
                if (point == null || point.type < 0 || point.type > 32) continue;
                output.Add(new PoseLandmark
                {
                    Type = (LandmarkType)point.type, X = point.x, Y = point.y, Z = point.z,
                    Visibility = point.visibility, Presence = Optional(point.presence)
                });
            }
            return output;
        }

        private static bool Finite(double number) => !double.IsNaN(number) && !double.IsInfinity(number);
        private static double? Optional(double number) => double.IsNaN(number) ? (double?)null : number;

#pragma warning disable CS0649 // JsonUtility writes these fields.
        [Serializable]
        private sealed class VideoDto
        {
            public int source;
            public MetadataDto metadata;
            public FrameDto[] frames;
        }

        [Serializable]
        private sealed class MetadataDto
        {
            public double fps;
            public bool constantFrameRateConfirmed;
            public int width, height, throwingHand, clockwiseRotationToUprightDegrees;
            public int standingReferenceFrame = -1;
            public double durationSeconds = double.NaN;
            public double captureSecondsPerPlaybackSecond = 1;
            public bool horizontallyMirroredAfterRotation;
            public string cameraSetupId;
        }

        [Serializable]
        private sealed class FrameDto
        {
            public int frameNumber = -1;
            public double timestampSeconds = double.NaN;
            public LandmarkDto[] imageLandmarks, worldLandmarks;
        }

        [Serializable]
        private sealed class LandmarkDto
        {
            public int type = -1;
            public double x = double.NaN, y = double.NaN, z = double.NaN;
            public double visibility;
            public double presence = double.NaN;
        }
#pragma warning restore CS0649
    }
}
