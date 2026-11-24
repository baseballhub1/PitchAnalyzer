using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using PitchAnalyzer.Core.Interfaces;
using PitchAnalyzer.Core.Models;

namespace PitchAnalyzer.Unity
{
    // The source owns decoding and inference. Coordinates are supplied in separate lists
    // using anatomical landmark IDs and the source video's playback time in seconds.
    public interface IPoseFrameSource
    {
        Task<VideoMetadata> ReadMetadataAsync(string input, CancellationToken cancellationToken);
        IAsyncEnumerable<PoseFrame> ReadFramesAsync(string input, CancellationToken cancellationToken);
    }

    public struct PoseReadProgress
    {
        public int FramesRead { get; set; }
        public double? PlaybackSeconds { get; set; }
        public double? Fraction { get; set; }
    }

    public sealed class PoseProviderAdapter : IPoseProvider
    {
        private readonly IPoseFrameSource source;
        private readonly IProgress<PoseReadProgress> progress;

        public PoseProviderAdapter(IPoseFrameSource source, IProgress<PoseReadProgress> progress = null)
        {
            this.source = source ?? throw new ArgumentNullException(nameof(source));
            this.progress = progress;
        }

        public async Task<PoseVideo> LoadAsync(string input, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var metadata = await source.ReadMetadataAsync(input, cancellationToken);
            if (metadata == null) throw new InvalidOperationException("영상 메타데이터를 읽을 수 없습니다.");

            var video = new PoseVideo { Metadata = metadata, Source = PoseDataSource.MediaPipe };
            await foreach (var frame in source.ReadFramesAsync(input, cancellationToken).WithCancellation(cancellationToken))
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (frame == null) throw new InvalidOperationException("프레임 데이터가 비어 있습니다.");
                video.Frames.Add(frame);
                progress?.Report(new PoseReadProgress
                {
                    FramesRead = video.Frames.Count,
                    PlaybackSeconds = frame.TimestampSeconds,
                    Fraction = metadata.DurationSeconds > 0 && frame.TimestampSeconds.HasValue
                        ? Math.Max(0, Math.Min(1, frame.TimestampSeconds.Value / metadata.DurationSeconds.Value))
                        : (double?)null
                });
            }
            cancellationToken.ThrowIfCancellationRequested();
            return video;
        }
    }
}
