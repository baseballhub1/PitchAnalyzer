using System.Globalization;
using System.Text.Json;
using PitchAnalyzer.Core.Comparison;
using PitchAnalyzer.Core.Models;
using PitchAnalyzer.Sample;
using PitchAnalyzer.Core.Analysis;
using PitchAnalyzer.Core.Presentation;
using Engine = PitchAnalyzer.Core.Analysis.PitchAnalyzer;

if (args is ["--evaluate", var manifest, var split])
    return await GroundTruthEvaluation.Run(manifest, split);
if (args.Length > 0 && args[0] == "--ball") return await BallConsole.Run(args);

try
{
    var positional = new List<string>();
    string? export = null;
    bool suite = false, filtered = false, production = false;
    for (int i = 0; i < args.Length; i++)
        switch (args[i])
        {
            case "--export" when i + 1 < args.Length: export = args[++i]; break;
            case "--suite": suite = true; break;
            case "--filtered": filtered = true; break;
            case "--production": production = true; break;
            default:
                if (args[i].StartsWith("--")) throw new ArgumentException("Unknown or incomplete option: " + args[i]);
                positional.Add(args[i]); break;
        }
    if (positional.Count is not (0 or 2) || suite && positional.Count != 0)
        throw new ArgumentException("Usage: PitchAnalyzer.Sample [a.json b.json] [--production] [--filtered] [--export directory] | --suite [--export directory]");
    if (suite)
    {
        var engine = new Engine(new AnalysisSettings { UseProductionEventDetectionForSyntheticData = true });
        var baseline = engine.Analyze(await SyntheticScenarios.Create("right"));
        Console.WriteLine("SYNTHETIC fixtures using production heuristics. This is NOT real-video accuracy validation.");
        foreach (var name in SyntheticScenarios.Names)
        {
            var result = engine.Analyze(await SyntheticScenarios.Create(name));
            var model = new ComparisonViewModel(baseline, result, filtered);
            Console.WriteLine($"\nScenario: {name}; events={result.Raw.Events.Values.Count(e => e.Success && e.Phase <= PitchingPhase.End)}/6; measurements={result.Raw.Values.Values.Count(v => v.Success)}");
            Print(model);
            Save(model, export, name);
        }
        return 0;
    }
    var provider = new JsonPoseProvider();
    var analyzer = new Engine(new AnalysisSettings { UseProductionEventDetectionForSyntheticData = production });
    var a = analyzer.Analyze(await provider.LoadAsync(positional.Count == 0
        ? Path.Combine(AppContext.BaseDirectory, "video_a_landmarks.json") : positional[0]));
    var b = analyzer.Analyze(await provider.LoadAsync(positional.Count == 0
        ? Path.Combine(AppContext.BaseDirectory, "video_b_landmarks.json") : positional[1]));
    var view = new ComparisonViewModel(a, b, filtered);
    Print(view);
    Save(view, export, "comparison");
    return 0;
}
catch (Exception ex) when (ex is InvalidDataException || ex is IOException or UnauthorizedAccessException or JsonException or ArgumentException)
{
    Console.Error.WriteLine(ex.Message);
    return ex is ArgumentException ? 2 : 1;
}

static void Print(ComparisonViewModel model)
{
    var comparison = model.Comparison;
    var a = comparison.A; var b = comparison.B;
    Console.WriteLine($"A = {a.Source}, B = {b.Source}; {(comparison.UsesFilteredData ? "filtered" : "raw")}, projected 2D; score is evidence, not accuracy probability.");
    if (comparison.CameraWarning is not null) Console.WriteLine(comparison.CameraWarning);
    Console.WriteLine("| Metric | A | B | B - A |");
    Console.WriteLine("|---|---:|---:|---:|");
    foreach (var row in comparison.Rows)
        Console.WriteLine($"| {row.Metric} | {Format(row.A)} | {Format(row.B)} | {Format(row.Difference, true)} |");
    foreach (var diagnostic in a.Diagnostics) Console.WriteLine($"A: {diagnostic}");
    foreach (var diagnostic in b.Diagnostics) Console.WriteLine($"B: {diagnostic}");
    foreach (var item in new[] { ("A", model.EventsA), ("B", model.EventsB) })
        foreach (var e in item.Item2.Values)
            Console.WriteLine($"{item.Item1} {e.Phase}: frame={e.FrameNumber}, time={e.TimestampSeconds:F4}s, evidence={e.Confidence:F2}, manual={e.IsManual}, reason={e.FailureReason}");
}

static void Save(ComparisonViewModel model, string? directory, string name)
{
    if (directory == null) return;
    Directory.CreateDirectory(directory);
    File.WriteAllText(Path.Combine(directory, name + ".json"), AnalysisExporter.Json(model));
    File.WriteAllText(Path.Combine(directory, name + ".csv"), AnalysisExporter.Csv(model));
}

static string Format(MeasurementResult result, bool showSign = false) =>
    result.Value is double value
        ? value.ToString(showSign ? "+0.00;-0.00;0.00" : "0.00", CultureInfo.InvariantCulture) + " " + result.Unit +
            $" [{result.Status}; evidence={result.Quality?.Score:F2}]" + (result.Quality?.Reasons.Count > 0 ? " " + string.Join("; ", result.Quality.Reasons) : "")
        : $"{result.Status}: {result.FailureReason}";
