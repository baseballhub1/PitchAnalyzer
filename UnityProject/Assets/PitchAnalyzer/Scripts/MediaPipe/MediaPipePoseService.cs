#nullable enable
using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using PitchAnalyzer.Core.Models;

namespace PitchAnalyzer.Unity.Pose
{
    public interface IMediaPipePoseBackend : IDisposable
    {
        PoseFrame Detect(byte[] rgba, int width, int height, PoseImageFile frame, long milliseconds);
    }

    public sealed class MediaPipePoseService : IAsyncDisposable
    {
        private readonly IMediaPipePoseBackend backend;
        private readonly PoseMode mode;
        private readonly SemaphoreSlim gate = new SemaphoreSlim(1, 1);
        private long lastMilliseconds = -1;
        private int lastFrame = -1;
        private bool disposed;
        private bool failed;

        public static Func<byte[], MediaPipeConfiguration, IMediaPipePoseBackend>? Factory { private get; set; }
        public double InitializationMs { get; private set; }
        public double LastInferenceMs { get; private set; }

        private MediaPipePoseService(IMediaPipePoseBackend backend, PoseMode mode)
        { this.backend = backend; this.mode = mode; }

        public static async Task<MediaPipePoseService> OpenAsync(byte[] model, MediaPipeConfiguration settings, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            settings.Validate();
            var factory = Factory ?? throw new InvalidOperationException("MediaPipe 브리지가 없습니다. 패키지와 Unity Console을 확인하세요.");
            var watch = Stopwatch.StartNew();
            var backend = await Task.Run(() => factory(model, settings), token);
            var service = new MediaPipePoseService(backend, settings.Mode) { InitializationMs = watch.Elapsed.TotalMilliseconds };
            if (token.IsCancellationRequested)
            {
                await service.DisposeAsync();
                token.ThrowIfCancellationRequested();
            }
            return service;
        }

        public async Task<PoseFrame> DetectAsync(byte[] rgba, int width, int height, PoseImageFile frame, CancellationToken token, long? nativeTimestamp = null)
        {
            if (width <= 0 || height <= 0 || rgba == null || rgba.LongLength < (long)width * height * 4)
                throw new ArgumentException("RGBA 이미지 버퍼 크기가 잘못되었습니다.");
            await gate.WaitAsync(token);
            try
            {
                if (disposed || failed) throw new InvalidOperationException("추론 세션을 새로 시작하세요.");
                long timestamp = nativeTimestamp ?? PoseFrameConverter.VideoMilliseconds(frame.Seconds);
                if (mode == PoseMode.Video && (timestamp <= lastMilliseconds || frame.Number <= lastFrame))
                    throw new ArgumentException("VIDEO 프레임 번호와 타임스탬프는 증가해야 합니다.");

                var watch = Stopwatch.StartNew();
                PoseFrame result;
                try { result = await Task.Run(() => backend.Detect(rgba, width, height, frame, timestamp), token); }
                catch { failed = true; throw; }
                LastInferenceMs = watch.Elapsed.TotalMilliseconds;
                lastMilliseconds = timestamp;
                lastFrame = frame.Number;
                token.ThrowIfCancellationRequested();
                return result;
            }
            finally { gate.Release(); }
        }

        public async ValueTask DisposeAsync()
        {
            await gate.WaitAsync();
            try
            {
                if (disposed) return;
                disposed = true;
                await Task.Run(() => backend.Dispose());
            }
            finally { gate.Release(); }
        }
    }
}
