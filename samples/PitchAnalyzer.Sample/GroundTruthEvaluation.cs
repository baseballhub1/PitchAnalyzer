using System.Text.Json;
using System.Text.Json.Serialization;
using PitchAnalyzer.Core.Models;
using Engine = PitchAnalyzer.Core.Analysis.PitchAnalyzer;

namespace PitchAnalyzer.Sample;

internal static class GroundTruthEvaluation
{
    public static async Task<int> Run(string path, string split)
    {
        if (split is not ("tune" or "evaluation"))
        {
            Console.Error.WriteLine("Select tune or evaluation.");
            return 2;
        }
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.Add(new JsonStringEnumConverter());
        try
        {
            string root = Path.GetDirectoryName(Path.GetFullPath(path))!;
            var clips = JsonSerializer.Deserialize<Clip[]>(await File.ReadAllTextAsync(path), options)
                ?? throw new InvalidDataException("Expected a list of manually labeled clips.");
            var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var clip in clips)
                if (!paths.Add(Path.GetFullPath(Path.Combine(root, clip.PoseJson))))
                    throw new InvalidDataException("Each pose input must appear only once across the two splits.");
            var selected = clips.Where(clip => clip.Split == split).ToArray();
            if (selected.Length == 0) throw new InvalidDataException("No labeled clips in this split.");
            var events = new List<(PitchingPhase Phase, string State, int? FrameError, double? TimeError)>();
            var metrics = new List<(Metric Metric, double? Error)>();
            foreach (var clip in selected)
            {
                var pose = await new JsonPoseProvider().LoadAsync(Path.Combine(root, clip.PoseJson));
                if (pose.Source != PoseDataSource.MediaPipe) throw new InvalidDataException("Expected imported MediaPipe pose JSON.");
                pose.Metadata.ThrowingHand = clip.Hand;
                pose.Metadata.StandingReferenceFrame = clip.ReferenceFrame;
                pose.Metadata.ReferenceTopY = clip.ReferenceTop;
                pose.Metadata.ReferenceGroundY = clip.ReferenceGround;
                if (clip.SlowMotion is double rate && double.IsFinite(rate) && rate >= 1)
                {
                    pose.Metadata.CaptureSpeedKnown = true;
                    pose.Metadata.CaptureSecondsPerPlaybackSecond = 1 / rate;
                }
                var actual = new Engine().Analyze(pose).Raw;
                foreach (var label in clip.Events)
                {
                    actual.Events.TryGetValue(label.Key, out var found);
                    double? expectedTime = label.Value.HasValue
                        ? (pose.Frames.SingleOrDefault(f => f.FrameNumber == label.Value)
                            ?? throw new InvalidDataException($"Missing reference frame {label.Value}.")).TimestampSeconds
                            * pose.Metadata.CaptureSecondsPerPlaybackSecond : null;
                    int? automatic = found?.FrameNumber;
                    int? error = automatic - label.Value;
                    double? dt = found?.TimestampSeconds - expectedTime;
                    string state = label.Value.HasValue ? automatic.HasValue ? "detected" : "missed"
                        : automatic.HasValue ? "false positive" : "correct absent";
                    events.Add((label.Key, state, error, dt));
                    Console.WriteLine(FormattableString.Invariant(
                        $"{clip.PoseJson} {label.Key}: reference={label.Value} automatic={automatic} frame_error={error} time_error_s={dt:F6} {state}"));
                }
                foreach (var reference in clip.Measurements)
                {
                    var value = actual.Values[reference.Key];
                    double? error = value.Success && value.Unit == reference.Value.Unit && value.Basis == reference.Value.Basis
                        ? value.Value - reference.Value.Value : null;
                    metrics.Add((reference.Key, error));
                    Console.WriteLine(FormattableString.Invariant(
                        $"{clip.PoseJson} {reference.Key}: reference={reference.Value.Value} automatic={value.Value} error={error:F6}"));
                }
            }
            foreach (var group in events.GroupBy(row => row.Phase))
            {
                int detected = group.Count(row => row.State == "detected");
                int missed = group.Count(row => row.State == "missed");
                var frames = group.Where(row => row.FrameError.HasValue).Select(row => Math.Abs((double)row.FrameError!.Value));
                var times = group.Where(row => row.TimeError.HasValue).Select(row => Math.Abs(row.TimeError!.Value));
                Console.WriteLine($"{group.Key}: detected={detected}/{detected + missed} missed={missed} false_positives={group.Count(row => row.State == "false positive")} {Summary(frames, "frame")} {Summary(times, "s")}");
            }
            foreach (var group in metrics.GroupBy(row => row.Metric))
                Console.WriteLine($"{group.Key}: comparable={group.Count(x => x.Error.HasValue)}/{group.Count()} {Summary(group.Where(x => x.Error.HasValue).Select(x => Math.Abs(x.Error!.Value)), "unit")}");
            return 0;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or JsonException or ArgumentException or UnauthorizedAccessException or InvalidOperationException)
        {
            Console.Error.WriteLine(ex.Message);
            return 1;
        }
    }

    private static string Summary(IEnumerable<double> values, string unit)
    {
        var data = values.ToArray();
        return data.Length == 0 ? $"MAE_{unit}=n/a max_{unit}=n/a"
            : FormattableString.Invariant($"MAE_{unit}={data.Average():F6} max_{unit}={data.Max():F6}");
    }

    private sealed record Clip(string PoseJson, string Split, ThrowingHand Hand, int? ReferenceFrame,
        double? ReferenceTop, double? ReferenceGround, double? SlowMotion)
    {
        public Dictionary<PitchingPhase, int?> Events { get; init; } = new();
        public Dictionary<Metric, ManualMeasurement> Measurements { get; init; } = new();
    }
    private sealed record ManualMeasurement(double Value, string Unit, string? Basis);
}
