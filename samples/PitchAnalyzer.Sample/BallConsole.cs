using System.Globalization;
using PitchAnalyzer.Core.BallTracking;
using PitchAnalyzer.Core.Models;
using Engine = PitchAnalyzer.Core.Analysis.PitchAnalyzer;

namespace PitchAnalyzer.Sample;

public static class BallConsole
{
    public static async Task<int> Run(string[] args)
    {
        try
        {
            if (args.Length < 3) throw new ArgumentException("Usage: --ball a.json b.json [--pose-a poses.json --pose-b poses.json --alignment-confirmed] [--manual-a N --manual-b N] [--export directory]");
            string? poseA = null, poseB = null, export = null;
            var oa = new BallReleaseOptions(); var ob = new BallReleaseOptions();
            for (int i = 3; i < args.Length; i++)
                switch (args[i])
                {
                    case "--pose-a" when i+1 < args.Length: poseA = args[++i]; break;
                    case "--pose-b" when i+1 < args.Length: poseB = args[++i]; break;
                    case "--manual-a" when i+1 < args.Length: oa.manualFrame = int.Parse(args[++i], CultureInfo.InvariantCulture); break;
                    case "--manual-b" when i+1 < args.Length: ob.manualFrame = int.Parse(args[++i], CultureInfo.InvariantCulture); break;
                    case "--alignment-confirmed": oa.alignmentConfirmed = ob.alignmentConfirmed = true; break;
                    case "--export" when i+1 < args.Length: export = args[++i]; break;
                    default: throw new ArgumentException("Unknown/incomplete ball option: " + args[i]);
                }
            var ta = BallTrackJson.Read(await File.ReadAllTextAsync(args[1]));
            var tb = BallTrackJson.Read(await File.ReadAllTextAsync(args[2]));
            PoseVideo? pa = poseA == null ? null : await new JsonPoseProvider().LoadAsync(poseA);
            PoseVideo? pb = poseB == null ? null : await new JsonPoseProvider().LoadAsync(poseB);
            var analyzer = new BallAnalyzer();
            var a = analyzer.Analyze(ta, pa, pa == null ? null : new Engine().Analyze(pa), oa);
            var b = analyzer.Analyze(tb, pb, pb == null ? null : new Engine().Analyze(pb), ob);
            Console.WriteLine($"Ball tracking: A={ta.provenance}, B={tb.provenance}; real baseball accuracy unvalidated.");
            Console.WriteLine($"Release A={a.Release.status} frame={a.Release.frame}; B={b.Release.status} frame={b.Release.frame}");
            Console.WriteLine("| Ball metric | A | B | B-A |");
            Console.WriteLine("|---|---|---|---|");
            foreach (var r in BallComparisonAnalyzer.Compare(a, b))
                Console.WriteLine($"| {r.Metric} | {Format(r.A)} | {Format(r.B)} | {Format(r.Difference)} |");
            foreach (var d in a.Diagnostics) Console.WriteLine("A: " + d);
            foreach (var d in b.Diagnostics) Console.WriteLine("B: " + d);
            if (export != null)
            {
                Directory.CreateDirectory(export);
                await File.WriteAllTextAsync(Path.Combine(export, "ball-comparison.json"), BallReportExporter.Json(a, b));
                await File.WriteAllTextAsync(Path.Combine(export, "ball-comparison.csv"), BallReportExporter.Csv(a, b));
            }
            return 0;
        }
        catch (Exception ex) when (ex is IOException or ArgumentException or System.Runtime.Serialization.SerializationException or FormatException)
        { Console.Error.WriteLine(ex.Message); return 1; }
    }
    private static string Format(MeasurementResult v) => v.Success ?
        $"{v.Value!.Value.ToString("0.000", CultureInfo.InvariantCulture)} {v.Unit} [{v.Status}]" : "Unavailable: " + v.FailureReason;
}
