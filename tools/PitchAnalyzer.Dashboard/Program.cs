using System.Collections.Concurrent;
using System.Text.Json;
using PitchAnalyzer.Core.Analysis;
using PitchAnalyzer.Core.BallTracking;
using PitchAnalyzer.Core.Dashboard;
using PitchAnalyzer.Core.Models;
using PitchAnalyzer.Sample;
using Engine=PitchAnalyzer.Core.Analysis.PitchAnalyzer;

var repo=FindRepo();
var output=Path.Combine(repo,"BuildLogs","Stage8");Directory.CreateDirectory(output);
var history=new AnalysisHistoryStore(Path.Combine(output,"History"));
var records=new ConcurrentDictionary<string,AnalysisRecord>();
var jsonOptions=new JsonSerializerOptions{IncludeFields=true};
var poseA=await new JsonPoseProvider().LoadAsync(Path.Combine(repo,"samples/video_a_landmarks.json"));
var poseB=await new JsonPoseProvider().LoadAsync(Path.Combine(repo,"samples/video_b_landmarks.json"));
var ball=BallTrackJson.Read(await File.ReadAllTextAsync(Path.Combine(repo,"samples/ball_tracking_contract.json")));
var engine=new Engine(new AnalysisSettings{RetainCoachingFrames=true});var pa=engine.Analyze(poseA);var pb=engine.Analyze(poseB);var br=new BallAnalyzer().Analyze(ball);
var demo=DashboardBuilder.Build(poseA,pa,poseB,pb,ball,br,ball,br,fileA:"video_a_landmarks.json",fileB:"video_b_landmarks.json");
demo.coaching=CoachingAnalyzer.Build(demo,poseA,pa,poseB,pb);
demo.analysisEngine=PlayerDatabase.EngineVersion;
demo.notice+=" 가상 관절과 공은 각각 별도 표본이며 동일 투구를 나타내지 않습니다. 손목–공 원본 정합성을 확인하지 않았습니다.";
records[demo.analysisId]=MakeRecord(demo,new AnalysisSettings(),ball,ball,"가상 관절/공 별도 표본",poseA,poseB);
File.WriteAllText(Path.Combine(output,"dashboard.html"),DashboardReport.Html(demo));
File.WriteAllText(Path.Combine(output,"dashboard.json"),DashboardJson.Write(demo));
File.WriteAllText(Path.Combine(output,"report.csv"),DashboardReport.Csv(demo));
File.WriteAllText(Path.Combine(output,"report.json"),DashboardJson.Write(DashboardJson.PublicReport(demo)));
Console.WriteLine("Standalone preview: "+Path.Combine(output,"dashboard.html"));
if(args.Contains("--export-only"))return;
int port=5088;int portIndex=Array.IndexOf(args,"--port");if(portIndex>=0)port=int.Parse(args[portIndex+1]);
if(port is <1024 or >65535)throw new ArgumentException("Port must be 1024..65535.");
var builder=WebApplication.CreateBuilder(Array.Empty<string>());
builder.WebHost.UseUrls("http://127.0.0.1:"+port);
builder.WebHost.ConfigureKestrel(o=>o.Limits.MaxRequestBodySize=32*1024*1024);
builder.Services.ConfigureHttpJsonOptions(o=>o.SerializerOptions.IncludeFields=true);
var app=builder.Build();
var players=new PlayerDatabase(Environment.GetEnvironmentVariable("PITCHANALYZER_DB")??
    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PitchAnalyzer","players.sqlite"));
app.Use(async(context,next)=>
{
    if(context.Request.Host.Host!="127.0.0.1"&&context.Request.Host.Host!="localhost"){context.Response.StatusCode=403;return;}
    if(context.Request.Path.StartsWithSegments("/api/library")&&context.Request.Headers["Sec-Fetch-Site"]=="cross-site"){context.Response.StatusCode=403;return;}
    string origin=context.Request.Headers.Origin.ToString();
    if(origin.Length>0&&origin!="http://"+context.Request.Host){context.Response.StatusCode=403;return;}
    context.Response.Headers["X-Content-Type-Options"]="nosniff";
    try{await next(context);}
    catch(OperationCanceledException)when(context.RequestAborted.IsCancellationRequested){ }
    catch(Microsoft.Data.Sqlite.SqliteException e)when(e.SqliteErrorCode==19)
    {context.Response.StatusCode=409;await context.Response.WriteAsync("Invalid or conflicting player, session or record.");}
    catch(Exception e)when(e is ArgumentException or FormatException or InvalidDataException or IOException or JsonException or Microsoft.Data.Sqlite.SqliteException or System.Runtime.Serialization.SerializationException)
    {context.Response.StatusCode=400;await context.Response.WriteAsync("Invalid input or unavailable analysis record. "+(e is JsonException?"JSON format error.":e is FileNotFoundException?"Record not found.":e.Message.Replace(repo,"[local]")));}
});
app.MapGet("/",()=>Results.Content(DashboardReport.Html(demo),"text/html; charset=utf-8"));
app.MapGet("/api/demo",()=>Json(demo));
PlayerEndpoints.Map(app,players,records,history,repo);
app.MapPost("/api/video", async (HttpRequest request, CancellationToken cancellationToken) =>
    await VideoImport.Read(request, repo, cancellationToken));
app.MapPost("/api/analyze",(AnalyzeRequest input)=>
{
    if(input.poseA.ValueKind!=JsonValueKind.Object||input.poseB.ValueKind!=JsonValueKind.Object||input.manualA==null||input.manualB==null)throw new InvalidDataException("Both pose JSON objects and valid manual frame lists are required.");
    var settings=new AnalysisSettings{UseProductionEventDetectionForSyntheticData=input.production};
    var a=Prepare(input.poseA,input.ballA,input.handA,input.editA);
    var b=Prepare(input.poseB,input.ballB,input.handB,input.editB);
    DashboardDocument Build(bool corrected)
    {
        settings.RetainCoachingFrames=corrected;
        var analyzer=new Engine(settings);
        var ar=analyzer.Analyze(a.Pose,corrected?Manual(input.manualA):null);
        var br=analyzer.Analyze(b.Pose,corrected?Manual(input.manualB):null);
        var d=DashboardBuilder.Build(a.Pose,ar,b.Pose,br,a.Track,Ball(a,ar),b.Track,Ball(b,br),
            corrected&&input.filtered,input.fileA??"A.json",input.fileB??"B.json",a.Edits.aligned,b.Edits.aligned,normalizeProgress:true);
        d.a.captureQuality!.groundReferenceMetersPerPixel=corrected?a.GroundScale:null;
        d.b.captureQuality!.groundReferenceMetersPerPixel=corrected?b.GroundScale:null;
        d.a.captureQuality.projectedStrideMeters=corrected?a.ProjectedStrideMeters(ar,input.filtered):null;
        d.b.captureQuality.projectedStrideMeters=corrected?b.ProjectedStrideMeters(br,input.filtered):null;
        if(corrected)d.coaching=CoachingAnalyzer.Build(d,a.Pose,ar,b.Pose,br,input.targetB,input.samePitcher);
        d.analysisEngine=PlayerDatabase.EngineVersion;
        return d;
    }
    var before=input.filtered||a.HasCorrections||b.HasCorrections||input.manualA.Count+input.manualB.Count>0?Build(false):null;
    a.Apply();b.Apply();
    var d=Build(true);
    d.beforeCorrection=before?.metrics;
    records[d.analysisId]=MakeRecord(d,settings,a.Track,b.Track,
        JsonSerializer.Serialize(new{input.manualA,input.manualB,input.editA,input.editB},jsonOptions),a.Pose,b.Pose);
    return Json(d);
});
app.MapPost("/api/export/{format}",(string format,JsonElement body)=>
{
    var d=DashboardJson.Read(body.GetRawText());
    return format switch{"html"=>Results.File(System.Text.Encoding.UTF8.GetBytes(DashboardReport.Html(d)),"text/html","pitch-report.html"),
        "json"=>Results.File(System.Text.Encoding.UTF8.GetBytes(DashboardJson.Write(DashboardJson.PublicReport(d))),"application/json","pitch-report.json"),
        "coaching-csv" when d.coaching!=null=>Results.File(System.Text.Encoding.UTF8.GetPreamble().Concat(System.Text.Encoding.UTF8.GetBytes(DashboardReport.CoachingCsv(d.coaching))).ToArray(),"text/csv","pitch-coaching.csv"),
        "csv"=>Results.File(System.Text.Encoding.UTF8.GetPreamble().Concat(System.Text.Encoding.UTF8.GetBytes(DashboardReport.Csv(d))).ToArray(),"text/csv","pitch-report.csv"),_=>Results.BadRequest("Unknown format")};
});
app.MapGet("/api/history",()=>Results.Json(history.ListIds().Select(id=>{try{var r=history.Load(id);return new{r.analysisId,r.createdUtc,r.pitcherName};}catch(IOException){return null;}}).Where(r=>r!=null)));
app.MapGet("/api/history/{id}",(string id)=>{var r=history.Load(id);records[r.analysisId]=r;return Json(r);});
app.MapPost("/api/history",(SaveRequest request)=>
{
    var d=DashboardJson.Read(request.dashboard.GetRawText());
    if(!records.TryGetValue(d.analysisId,out var r))r=new AnalysisRecord{analysisId=d.analysisId,createdUtc=d.createdUtc,settingsJson="Imported result snapshot; original settings unavailable."};
    r.dashboard=d;r.pitcherName=request.pitcherName??"";r.notes=request.notes??"";history.Save(r);records[r.analysisId]=r;return Results.Ok(new{r.analysisId});
});
app.MapPost("/api/recompare",(CompareRequest request)=>
{
    var a=history.Load(request.a);var b=history.Load(request.b);var d=DashboardBuilder.Recompare(a.dashboard,b.dashboard);
    records[d.analysisId]=new AnalysisRecord{analysisId=d.analysisId,createdUtc=d.createdUtc,dashboard=d,settingsJson=JsonSerializer.Serialize(new{a=a.settingsJson,b=b.settingsJson}),
        calibrationAJson=a.calibrationAJson,calibrationBJson=b.calibrationBJson,manualCorrectionsJson=JsonSerializer.Serialize(new{a=a.manualCorrectionsJson,b=b.manualCorrectionsJson})};
    return Json(d);
});
await app.RunAsync();

IResult Json<T>(T value)=>Results.Content(DashboardJson.Write(value),"application/json; charset=utf-8");
AnalysisRecord MakeRecord(DashboardDocument d,AnalysisSettings s,BallTrackDocument? a,BallTrackDocument? b,string manual,PoseVideo poseA,PoseVideo poseB)=>new(){analysisId=d.analysisId,createdUtc=d.createdUtc,dashboard=d,
    settingsJson=DashboardJson.Write(new DashboardSessionSettings{filtered=d.filtered,algorithmSettingsJson=JsonSerializer.Serialize(s,jsonOptions),a=DashboardInputSettings.Capture(poseA,a),b=DashboardInputSettings.Capture(poseB,b)}),calibrationAJson=JsonSerializer.Serialize(a?.calibration,jsonOptions),calibrationBJson=JsonSerializer.Serialize(b?.calibration,jsonOptions),manualCorrectionsJson=manual};
static Dictionary<PitchingPhase,int> Manual(List<ManualPhase> phases)=>phases.ToDictionary(p=>p!=null&&Enum.TryParse<PitchingPhase>(p.phase,out var phase)&&Enum.IsDefined(phase)?phase:throw new InvalidDataException("Unknown manual event."),p=>p.frame);
static ReviewInput Prepare(JsonElement pose,JsonElement ball,string? hand,SlotEdits? edits) =>
    new(JsonPoseProvider.Parse(pose.GetRawText()),
        ball.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined?null:BallTrackJson.Read(ball.GetRawText()),hand,edits??new());
static BallAnalysis? Ball(ReviewInput s,PitchAnalysis p) => s.Track==null?null:new BallAnalyzer().Analyze(s.Track,s.Pose,p,
    new BallReleaseOptions { alignmentConfirmed=s.Edits.aligned, allowOccludedBracket=true, nearWristPixels=.03125*s.Track.width,
        separatedWristPixels=.046875*s.Track.width });
static string FindRepo(){var path=new DirectoryInfo(Directory.GetCurrentDirectory());while(path!=null){if(File.Exists(Path.Combine(path.FullName,"PitchAnalyzer.sln")))return path.FullName;path=path.Parent;}throw new DirectoryNotFoundException("Run inside PitchAnalyzer checkout.");}
public sealed class AnalyzeRequest{public JsonElement poseA,poseB,ballA,ballB;public string? fileA,fileB,handA,handB;public bool filtered,production,targetB,samePitcher;public List<ManualPhase> manualA=new(),manualB=new();public SlotEdits? editA,editB;}
public sealed class ManualPhase{public string phase="";public int frame;}
public sealed class SaveRequest{public JsonElement dashboard;public string? pitcherName,notes;}
public sealed class CompareRequest{public string a="",b="";}
