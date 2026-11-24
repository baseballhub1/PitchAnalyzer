using System.Text.Json;
using PitchAnalyzer.Core.Interfaces;
using PitchAnalyzer.Core.Models;

namespace PitchAnalyzer.Sample;

public sealed class JsonPoseProvider : IPoseProvider
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    public async Task<PoseVideo> LoadAsync(string input, CancellationToken cancellationToken = default)
    {
        using var stream = File.OpenRead(input);
        var video = await JsonSerializer.DeserializeAsync<PoseVideo>(stream, Options, cancellationToken);
        if (video is null || video.Metadata is null || video.Frames is null ||
            video.Frames.Any(f => f is null || f.ImageLandmarks is null || f.ImageLandmarks.Any(p => p is null)))
            throw new InvalidDataException("Missing or invalid JSON pose data.");
        return video;
    }
}
