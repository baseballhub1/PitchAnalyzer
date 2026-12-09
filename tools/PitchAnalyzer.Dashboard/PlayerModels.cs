using PitchAnalyzer.Core.Dashboard;

internal sealed record PlayerProfile(string Name,string? Team,int? Age,double? HeightCm,double? WeightKg,
    string? Hand,string? PitchStyle,string? Photo,string? Notes,bool Synthetic);
internal sealed record PlayerSession(long PitcherId,string Date,string Title,string? Notes);
internal sealed record PitchSave(long PitcherId,long? SessionId,string Date,string PitchType,string? Notes,
    string? AnalysisId,string? Slot,string? VideoPath,bool Synthetic,string? CacheKey);
internal sealed record PitchImport(PitchSave Pitch,string Content);
internal sealed record GoalSave(long PitcherId,string Title,string Metric,string ComparisonKey,string Operation,double Change,string Start,string End);
internal sealed record VideoLink(string? Path);
internal sealed record StoredMeasurement(string Metric,double? Value,string Unit,string Status,double? Evidence,string Method,
    string Basis,string? ComparisonKey,string Reason);
internal sealed record PitchSource(PitchSave Pitch,DashboardDocument? Dashboard,string? Settings,string? Calibration,string? Hash,
    IReadOnlyList<StoredMeasurement>? Csv=null,string? ImportKey=null);
internal sealed record SaveOutcome(long Id,bool Inserted);
