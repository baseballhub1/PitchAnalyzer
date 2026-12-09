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
var engine=new Engine();var pa=engine.Analyze(poseA);var pb=engine.Analyze(poseB);var br=new BallAnalyzer().Analyze(ball);
var demo=DashboardBuilder.Build(poseA,pa,poseB,pb,ball,br,ball,br,fileA:"video_a_landmarks.json",fileB:"video_b_landmarks.json");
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
app.Use(async(context,next)=>
{
    if(context.Request.Host.Host!="127.0.0.1"&&context.Request.Host.Host!="localhost"){context.Response.StatusCode=403;return;}
    string origin=context.Request.Headers.Origin.ToString();
    if(origin.Length>0&&origin!="http://"+context.Request.Host){context.Response.StatusCode=403;return;}
    context.Response.Headers["X-Content-Type-Options"]="nosniff";
    try{await next(context);}catch(Exception e)when(e is ArgumentException or InvalidDataException or IOException or JsonException or System.Runtime.Serialization.SerializationException)
    {context.Response.StatusCode=400;await context.Response.WriteAsync("Invalid input or unavailable analysis record. "+(e is JsonException?"JSON format error.":e is FileNotFoundException?"Record not found.":e.Message.Replace(repo,"[local]")));}
});
app.MapGet("/",()=>Results.Content(DashboardReport.Html(demo),"text/html; charset=utf-8"));
app.MapGet("/api/demo",()=>Json(demo));
app.MapPost("/api/analyze",(AnalyzeRequest input)=>
{
    if(input.poseA.ValueKind!=JsonValueKind.Object||input.poseB.ValueKind!=JsonValueKind.Object||input.manualA==null||input.manualB==null)throw new InvalidDataException("Both pose JSON objects and valid manual frame lists are required.");
    var a=JsonPoseProvider.Parse(input.poseA.GetRawText());var b=JsonPoseProvider.Parse(input.poseB.GetRawText());
    if(Enum.TryParse(input.handA,out ThrowingHand handA)&&handA!=ThrowingHand.Unspecified)a.Metadata.ThrowingHand=handA;
    if(Enum.TryParse(input.handB,out ThrowingHand handB)&&handB!=ThrowingHand.Unspecified)b.Metadata.ThrowingHand=handB;
    var settings=new AnalysisSettings{UseProductionEventDetectionForSyntheticData=input.production};
    var analyzer=new Engine(settings);var ar=analyzer.Analyze(a,Manual(input.manualA));var pr=analyzer.Analyze(b,Manual(input.manualB));
    var ba=input.ballA.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined?null:BallTrackJson.Read(input.ballA.GetRawText());
    var bb=input.ballB.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined?null:BallTrackJson.Read(input.ballB.GetRawText());
    var bra=ba==null?null:new BallAnalyzer().Analyze(ba,a,ar);var brb=bb==null?null:new BallAnalyzer().Analyze(bb,b,pr);
    var d=DashboardBuilder.Build(a,ar,b,pr,ba,bra,bb,brb,input.filtered,input.fileA??"A.json",input.fileB??"B.json");
    records[d.analysisId]=MakeRecord(d,settings,ba,bb,JsonSerializer.Serialize(new{input.manualA,input.manualB},jsonOptions),a,b);
    return Json(d);
});
app.MapPost("/api/export/{format}",(string format,JsonElement body)=>
{
    var d=DashboardJson.Read(body.GetRawText());
    return format switch{"html"=>Results.File(System.Text.Encoding.UTF8.GetBytes(DashboardReport.Html(d)),"text/html","pitch-report.html"),
        "json"=>Results.File(System.Text.Encoding.UTF8.GetBytes(DashboardJson.Write(DashboardJson.PublicReport(d))),"application/json","pitch-report.json"),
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
static Dictionary<PitchingPhase,int> Manual(List<ManualPhase> phases)=>phases.ToDictionary(p=>Enum.TryParse<PitchingPhase>(p.phase,out var phase)&&Enum.IsDefined(phase)?phase:throw new InvalidDataException("Unknown manual event."),p=>p.frame);
static string FindRepo(){var path=new DirectoryInfo(Directory.GetCurrentDirectory());while(path!=null){if(File.Exists(Path.Combine(path.FullName,"PitchAnalyzer.sln")))return path.FullName;path=path.Parent;}throw new DirectoryNotFoundException("Run inside PitchAnalyzer checkout.");}
public sealed class AnalyzeRequest{public JsonElement poseA,poseB,ballA,ballB;public string? fileA,fileB,handA,handB;public bool filtered,production;public List<ManualPhase> manualA=new(),manualB=new();}
public sealed class ManualPhase{public string phase="";public int frame;}
public sealed class SaveRequest{public JsonElement dashboard;public string? pitcherName,notes;}
public sealed class CompareRequest{public string a="",b="";}
