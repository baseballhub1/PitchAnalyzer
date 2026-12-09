using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http.Features;
using PitchAnalyzer.Core.Analysis;
using PitchAnalyzer.Core.BallTracking;
using PitchAnalyzer.Core.Dashboard;
using PitchAnalyzer.Core.Models;
using PitchAnalyzer.Sample;
using Engine=PitchAnalyzer.Core.Analysis.PitchAnalyzer;

internal static class PlayerEndpoints
{
    private static readonly SemaphoreSlim VideoWorker=new(1);
    private sealed record CachedPitch(string Dashboard,string Hash,string Settings,string Calibration);

    internal static void Map(WebApplication app,PlayerDatabase db,ConcurrentDictionary<string,AnalysisRecord> records,
        AnalysisHistoryStore history,string repo)
    {
        var api=app.MapGroup("/api/library");
        api.MapGet("/overview",()=>db.Overview());
        api.MapGet("/players",(int? page,int? size,bool? details)=>db.ListPlayers(page??1,size??30,details??true));
        api.MapPost("/players",(PlayerProfile player)=>new {id=db.PutPlayer(null,player)});
        api.MapPut("/players/{id:long}",(long id,PlayerProfile player)=>new {id=db.PutPlayer(id,player)});
        api.MapDelete("/players/{id:long}",(long id)=>new {removed=db.Remove("player",id)});
        api.MapGet("/players/{id:long}/sessions",(long id,int? page,int? size)=>db.Sessions(id,page??1,size??30));
        api.MapPost("/sessions",(PlayerSession session)=>new {id=db.AddSession(session)});
        api.MapDelete("/sessions/{id:long}",(long id)=>new {removed=db.Remove("session",id)});
        api.MapGet("/players/{id:long}/pitches",(long id,long? session,int? page,int? size)=>db.PitchPage(id,session,page??1,size??30));
        api.MapGet("/pitches/{id:long}",(long id)=>db.Pitch(id));
        api.MapDelete("/pitches/{id:long}",(long id)=>new {removed=db.Remove("pitch",id)});
        api.MapPost("/pitches",(PitchSave[] inputs)=>db.Save(inputs.Select(Resolve).ToArray()));
        api.MapPut("/pitches/{id:long}/video",(long id,VideoLink link)=>{db.LinkVideo(id,link.Path);return Results.NoContent();});
        api.MapGet("/pitches/{id:long}/video",(long id)=>
        {
            var file=db.Video(id);
            var type=Path.GetExtension(file).ToLowerInvariant() switch {".webm"=>"video/webm",".mov"=>"video/quicktime",_=>"video/mp4"};
            return Results.File(file,type,enableRangeProcessing:true);
        });
        api.MapGet("/players/{id:long}/stats",(long id,long? session,string? from,string? to,string? metric)=>db.Stats(id,session,from,to,metric));
        api.MapGet("/players/{id:long}/goals",(long id)=>db.Goals(id));
        api.MapPost("/goals",(GoalSave goal)=>new {id=db.AddGoal(goal)});
        api.MapDelete("/goals/{id:long}",(long id)=>new {removed=db.Remove("goal",id)});
        api.MapPost("/import/json",(PitchImport input)=>
        {
            using var parsed=JsonDocument.Parse(input.Content);
            if(parsed.RootElement.ValueKind!=JsonValueKind.Object)throw new InvalidDataException("Expected a dashboard JSON object.");
            var wrapped=parsed.RootElement.TryGetProperty("dashboard",out var dashboard);
            var doc=DashboardJson.Read(wrapped?dashboard.GetRawText():input.Content);
            var record=wrapped?DashboardJson.Parse<AnalysisRecord>(input.Content):null;
            return db.Save(new[]{Source(input.Pitch,doc,record)});
        });
        api.MapPost("/import/csv",(PitchImport input)=>
        {
            var slot=input.Pitch.Slot??"A";
            IReadOnlyList<StoredMeasurement> measurements;
            try {measurements=PlayerDatabase.ReadLegacyCsv(input.Content,slot);}
            catch(Microsoft.VisualBasic.FileIO.MalformedLineException e){throw new InvalidDataException("Invalid quoted CSV row.",e);}
            string fingerprint=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(measurements))));
            return db.Save(new[]{new PitchSource(input.Pitch,null,null,null,null,measurements,"csv:"+fingerprint)});
        });
        api.MapGet("/players/{id:long}/csv",(long id)=>Download(db.ExportPlayer(id),"text/csv","pitcher-records.csv"));
        api.MapGet("/export",()=>Download(db.ExportAll(),"application/json","pitchanalyzer-local-data.json"));
        api.MapGet("/backup",()=>Download(db.Backup(),"application/vnd.sqlite3","pitchanalyzer.sqlite"));
        api.MapPost("/restore",async (HttpContext context,CancellationToken token)=>
        {
            if(context.Request.Query["confirm"]!="replace")throw new InvalidDataException("Confirm database replacement.");
            var limit=context.Features.Get<IHttpMaxRequestBodySizeFeature>();
            if(limit!=null&&!limit.IsReadOnly)limit.MaxRequestBodySize=null;
            var file=Path.GetTempFileName();
            try
            {
                await using(var output=File.Create(file))await context.Request.Body.CopyToAsync(output,token);
                db.Restore(file);
                return Results.NoContent();
            }
            finally {File.Delete(file);}
        });
        api.MapGet("/batch/{key}",(string key)=>Results.Content(LoadCache(key).Dashboard,"application/json"));
        api.MapPost("/batch",async (HttpRequest request,string? hand,CancellationToken token)=>
        {
            if(hand is not (null or "" or "Left" or "Right"))throw new InvalidDataException("Invalid throwing hand.");
            await VideoWorker.WaitAsync(token);
            try
            {
                return await VideoImport.WithUpload<IResult>(request,async (video,folder,name,ct)=>
                {
                    if(!string.Equals(Path.GetExtension(name),".mp4",StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException("Choose an MP4 clip.");
                    await using var file=File.OpenRead(video);
                    var hash=Convert.ToHexString(await SHA256.HashDataAsync(file,ct)).ToLowerInvariant();
                    var model=new FileInfo(VideoImport.ModelPath());
                    var key=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{PlayerDatabase.EngineVersion}|{model.FullName}|{model.Length}|{model.LastWriteTimeUtc.Ticks}|{hash}|{hand}"))).ToLowerInvariant();
                    var existing=db.Cached(key);
                    if(existing!=null)return Results.Json(new {key,cached=true});
                    var extracted=await VideoImport.Extract(video,folder,repo,ct);
                    var pose=JsonPoseProvider.Parse(extracted.Pose.GetRawText());
                    var ball=BallTrackJson.Read(extracted.Ball.GetRawText());
                    if(Enum.TryParse<ThrowingHand>(hand,out var throwing))pose.Metadata.ThrowingHand=throwing;
                    CaptureAssessment.Resolve(pose,null);
                    var engine=new Engine(new AnalysisSettings{RetainCoachingFrames=true});
                    var analysis=engine.Analyze(pose);
                    var other=new PoseVideo();
                    var otherAnalysis=engine.Analyze(other);
                    var release=new BallAnalyzer().Analyze(ball,pose,analysis,new BallReleaseOptions{alignmentConfirmed=true});
                    var doc=DashboardBuilder.Build(pose,analysis,other,otherAnalysis,ball,release,filtered:true,fileA:name,fileB:"",alignedA:true);
                    doc.coaching=CoachingAnalyzer.Build(doc,pose,analysis,other,otherAnalysis);
                    doc.analysisEngine=PlayerDatabase.EngineVersion;
                    ct.ThrowIfCancellationRequested();
                    db.Cache(key,JsonSerializer.Serialize(new CachedPitch(DashboardJson.Write(doc),hash,
                        DashboardJson.Write(DashboardInputSettings.Capture(pose,ball)),DashboardJson.Write(ball.calibration))));
                    return Results.Json(new {key,cached=false});
                },token);
            }
            finally {VideoWorker.Release();}
        });

        CachedPitch LoadCache(string key)=>JsonSerializer.Deserialize<CachedPitch>(
            db.Cached(PlayerDatabase.Digest(key)??"")??throw new FileNotFoundException())??throw new InvalidDataException("Cached result unavailable.");
        PitchSource Resolve(PitchSave pitch)
        {
            if(pitch.CacheKey!=null)
            {
                var cached=LoadCache(pitch.CacheKey);
                return new PitchSource(pitch with{Slot="A"},DashboardJson.Read(cached.Dashboard),cached.Settings,cached.Calibration,cached.Hash);
            }
            string id=pitch.AnalysisId??throw new InvalidDataException("Select an analysis result.");
            if(!records.TryGetValue(id,out var record))record=history.Load(id);
            return Source(pitch,record.dashboard,record);
        }
    }

    private static PitchSource Source(PitchSave pitch,DashboardDocument doc,AnalysisRecord? record)
    {
        var slot=pitch.Slot??"A";
        var settings=SlotSettings(record?.settingsJson,slot);
        return new PitchSource(pitch,doc,settings==null?null:DashboardJson.Write(settings),
            slot=="A"?record?.calibrationAJson:record?.calibrationBJson,settings?.ballSourceId);
    }

    private static DashboardInputSettings? SlotSettings(string? json,string slot)
    {
        string property=slot=="A"?"a":"b";
        // Recompare wraps each source record's settings as a JSON string under its slot.
        for(int depth=0;depth<16 && !string.IsNullOrWhiteSpace(json) && json.TrimStart().StartsWith('{');depth++)
        {
            using var envelope=JsonDocument.Parse(json);
            if(!envelope.RootElement.TryGetProperty(property,out var selected))return null;
            if(selected.ValueKind==JsonValueKind.Object)
                return DashboardJson.Parse<DashboardInputSettings>(selected.GetRawText());
            if(selected.ValueKind!=JsonValueKind.String)return null;
            json=selected.GetString();
        }
        return null;
    }

    private static IResult Download(string file,string mime,string name)=>Results.File(
        new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read,4096,FileOptions.DeleteOnClose),mime,name);
}
