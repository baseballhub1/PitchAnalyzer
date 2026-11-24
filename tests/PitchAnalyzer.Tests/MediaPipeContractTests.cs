using PitchAnalyzer.Core.Models;
using PitchAnalyzer.Unity.Pose;
using Xunit;

namespace PitchAnalyzer.Tests;

public sealed class MediaPipeContractTests
{
    [Theory]
    [InlineData(0.1, 1)]
    [InlineData(0.099, 1)]
    [InlineData(0.1004, 1)]
    [InlineData(0.13, 0)]
    public void RejectsDuplicateOrBackwardSequenceBeforeInference(double second, int number)
    {
        Assert.Throws<ArgumentException>(() => PoseFrameConverter.ValidateSequence(new[]
        {
            new PoseImageFile("first", 0, 0.1), new PoseImageFile("second", number, second)
        }));
    }

    [Fact]
    public void FrameGapsAndSubMillisecondOriginalTimesArePreserved()
    {
        var frames = new[] { new PoseImageFile("a", 2, 0.0004), new PoseImageFile("b", 7, 0.0401) };
        PoseFrameConverter.ValidateSequence(frames);
        var frame = PoseFrameConverter.Create(frames[1].Number, frames[1].Seconds);
        Assert.Equal(7, frame.FrameNumber);
        Assert.Equal(0.0401, frame.TimestampSeconds);
        Assert.Empty(frame.ImageLandmarks);
        Assert.Empty(frame.WorldLandmarks);
    }

    [Fact]
    public void OrientsAsymmetricRgbaAndProjectsLandmarksBackToRawImage()
    {
        byte[] raw = { 1, 0, 0, 255, 2, 0, 0, 255, 3, 0, 0, 255, 4, 0, 0, 255, 5, 0, 0, 255, 6, 0, 0, 255 };
        var output = new byte[raw.Length];
        Assert.Equal((3, 2), PoseFrameConverter.OrientRgba(raw, output, 2, 3, 90, true));
        Assert.Equal(new byte[] { 1, 3, 5, 2, 4, 6 }, output.Where((_, i) => i % 4 == 0));

        var landmark = new PoseLandmark { X = .75, Y = .25, Z = .5, Visibility = double.NaN };
        var world = new PoseLandmark { X = .2, Y = .3, Z = .4 };
        var frame = PoseFrameConverter.Create(3, .1, new() { landmark }, new() { world });
        PoseFrameConverter.RestoreImageCoordinates(frame, 90, true, 1.5);
        Assert.Equal((.25, .75, .75), (landmark.X, landmark.Y, landmark.Z));
        Assert.True(double.IsNaN(landmark.Visibility));
        Assert.Null(landmark.Presence);
        Assert.Equal((.2, .3, .4), (world.X, world.Y, world.Z));
    }

    [Fact]
    public async Task IndependentSessionsAcceptTheSameTimeAndReleaseBothBackends()
    {
        var backends = new List<FakeBackend>();
        MediaPipePoseService.Factory = (_, _) => { var backend = new FakeBackend(); backends.Add(backend); return backend; };
        try
        {
            var configuration = new MediaPipeConfiguration { Mode = PoseMode.Video };
            var frame = new PoseImageFile("frame", 0, .05);
            await using (var sessionA = await MediaPipePoseService.OpenAsync(new byte[1], configuration, default))
            await using (var sessionB = await MediaPipePoseService.OpenAsync(new byte[1], configuration, default))
            {
                await sessionA.DetectAsync(new byte[4], 1, 1, frame, default);
                await sessionB.DetectAsync(new byte[4], 1, 1, frame, default);
                await Assert.ThrowsAsync<ArgumentException>(() =>
                    sessionA.DetectAsync(new byte[4], 1, 1, frame, default));
            }
            Assert.Equal(2, backends.Count);
            Assert.All(backends, backend => { Assert.Equal(1, backend.Calls); Assert.True(backend.Disposed); });
        }
        finally { MediaPipePoseService.Factory = null; }
    }

    [Fact]
    public async Task CancellationAfterBackendRunsSuppressesResultAndDisposes()
    {
        using var cts = new CancellationTokenSource();
        var backend = new FakeBackend(cts.Cancel);
        MediaPipePoseService.Factory = (_, _) => backend;
        try
        {
            await using (var service = await MediaPipePoseService.OpenAsync(new byte[1], new MediaPipeConfiguration(), default))
            {
                await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                    service.DetectAsync(new byte[4], 1, 1, new PoseImageFile("a", 0, 0), cts.Token));
            }
            Assert.True(backend.Disposed);
        }
        finally { MediaPipePoseService.Factory = null; }
    }

    private sealed class FakeBackend : IMediaPipePoseBackend
    {
        private readonly Action? onDetect;
        public FakeBackend(Action? onDetect = null) => this.onDetect = onDetect;
        public int Calls { get; private set; }
        public bool Disposed { get; private set; }

        public PoseFrame Detect(byte[] rgba, int width, int height, PoseImageFile frame, long milliseconds)
        {
            Calls++;
            onDetect?.Invoke();
            return PoseFrameConverter.Create(frame.Number, frame.Seconds);
        }

        public void Dispose() => Disposed = true;
    }
}
