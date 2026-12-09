using System.Text.Json;
using System.Text.Json.Serialization;
using PitchAnalyzer.Core.Interfaces;
using PitchAnalyzer.Core.Models;

namespace PitchAnalyzer.Sample;

public sealed class JsonPoseProvider : IPoseProvider
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new NullableNumber() }
    };

    public async Task<PoseVideo> LoadAsync(string input, CancellationToken cancellationToken = default)
    {
        using var stream = File.OpenRead(input);
        var video = await JsonSerializer.DeserializeAsync<PoseVideo>(stream, Options, cancellationToken);
        return Validate(video);
    }

    public static PoseVideo Parse(string json) => Validate(JsonSerializer.Deserialize<PoseVideo>(json, Options));

    private static PoseVideo Validate(PoseVideo? video)
    {
        if (video is null || video.Metadata is null || video.Frames is null ||
            video.Frames.Any(f => f is null || f.ImageLandmarks is null || f.ImageLandmarks.Any(p => p is null)))
            throw new InvalidDataException("Missing or invalid JSON pose data.");
        return video;
    }

    private sealed class NullableNumber : JsonConverter<double>
    {
        public override double Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) =>
            reader.TokenType == JsonTokenType.Null ? double.NaN : reader.GetDouble();

        public override void Write(Utf8JsonWriter writer, double value, JsonSerializerOptions options)
        {
            if (double.IsFinite(value)) writer.WriteNumberValue(value);
            else writer.WriteNullValue();
        }
    }
}
