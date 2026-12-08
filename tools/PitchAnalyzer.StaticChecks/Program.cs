using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

if (args.Length != 1 || !Directory.Exists(args[0]))
{
    Console.Error.WriteLine("Usage: PitchAnalyzer.StaticChecks <Unity Assets directory>");
    return 2;
}
int errors = 0, files = 0;
foreach (var file in Directory.EnumerateFiles(args[0], "*.cs", SearchOption.AllDirectories))
{
    files++;
    var tree = CSharpSyntaxTree.ParseText(File.ReadAllText(file), new CSharpParseOptions(LanguageVersion.CSharp9), file);
    foreach (var diagnostic in tree.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error))
    { Console.Error.WriteLine(diagnostic); errors++; }
}
Console.WriteLine($"Unity C# 9 syntax: {files} files, {errors} errors. Unity API resolution and runtime are NOT checked.");
return errors == 0 ? 0 : 1;
