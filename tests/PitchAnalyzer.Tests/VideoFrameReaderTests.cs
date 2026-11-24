using PitchAnalyzer.Unity.Pose;
using Xunit;

namespace PitchAnalyzer.Tests;

public sealed class VideoFrameReaderTests
{
    [Fact]
    public async Task ReadsMultipleFramesWithoutCombiningFrameBoundaries()
    {
        using var pipe = new FragmentedStream(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 });
        byte[] frame = new byte[4];
        Assert.True(await RawVideoFrameReader.ReadAsync(pipe, frame, default));
        Assert.Equal(new byte[] { 1, 2, 3, 4 }, frame);
        Assert.True(await RawVideoFrameReader.ReadAsync(pipe, frame, default));
        Assert.Equal(new byte[] { 5, 6, 7, 8 }, frame);
        Assert.False(await RawVideoFrameReader.ReadAsync(pipe, frame, default));
    }

    [Fact]
    public async Task ReportsTruncatedFrameInsteadOfYieldingStaleBytes()
    {
        using var pipe = new FragmentedStream(new byte[] { 1, 2, 3 });
        await Assert.ThrowsAsync<InvalidDataException>(() => RawVideoFrameReader.ReadAsync(pipe, new byte[4], default));
    }

    [Fact]
    public async Task ObservesCancellationBeforeReading()
    {
        using var pipe = new FragmentedStream(new byte[] { 1, 2, 3, 4 });
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            RawVideoFrameReader.ReadAsync(pipe, new byte[4], new CancellationToken(true)));
        Assert.Equal(0, pipe.Position);
    }

    private sealed class FragmentedStream(byte[] bytes) : MemoryStream(bytes)
    {
        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            base.ReadAsync(buffer, offset, Math.Min(2, count), cancellationToken);
    }
}
