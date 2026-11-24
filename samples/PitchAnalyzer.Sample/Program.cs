using System.Globalization;
using System.Text.Json;
using PitchAnalyzer.Core.Comparison;
using PitchAnalyzer.Core.Models;
using PitchAnalyzer.Sample;
using Engine = PitchAnalyzer.Core.Analysis.PitchAnalyzer;

if (args is ["--evaluate", var manifest, var split])
    return await GroundTruthEvaluation.Run(manifest, split);

if (args.Length is not (0 or 2))
{
    Console.Error.WriteLine("Usage: PitchAnalyzer.Sample [video_a_landmarks.json video_b_landmarks.json]");
    return 2;
}

try
{
    var provider = new JsonPoseProvider();
    var analyzer = new Engine();
    var a = analyzer.Analyze(await provider.LoadAsync(args.Length == 0
        ? Path.Combine(AppContext.BaseDirectory, "video_a_landmarks.json") : args[0]));
    var b = analyzer.Analyze(await provider.LoadAsync(args.Length == 0
        ? Path.Combine(AppContext.BaseDirectory, "video_b_landmarks.json") : args[1]));
    var comparison = new VideoComparisonAnalyzer().Compare(a, b);
    Console.WriteLine($"A = {a.Source}, B = {b.Source} (raw landmarks, projected 2D)");
    if (comparison.CameraWarning is not null) Console.WriteLine(comparison.CameraWarning);
    Console.WriteLine("| Metric | A | B | B - A |");
    Console.WriteLine("|---|---:|---:|---:|");
    foreach (var row in comparison.Rows)
        Console.WriteLine($"| {row.Metric} | {Format(row.A)} | {Format(row.B)} | {Format(row.Difference, true)} |");
    foreach (var diagnostic in a.Diagnostics) Console.WriteLine($"A: {diagnostic}");
    foreach (var diagnostic in b.Diagnostics) Console.WriteLine($"B: {diagnostic}");
    return 0;
}
catch (Exception ex) when (ex is InvalidDataException || ex is IOException or UnauthorizedAccessException or JsonException)
{
    Console.Error.WriteLine(ex.Message);
    return 1;
}

static string Format(MeasurementResult result, bool showSign = false) =>
    result.Value is double value
        ? value.ToString(showSign ? "+0.00;-0.00;0.00" : "0.00", CultureInfo.InvariantCulture) + " " + result.Unit
        : "Unavailable";
