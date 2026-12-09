using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using PitchAnalyzer.Core.Dashboard;

internal sealed partial class PlayerDatabase
{
    internal static string Date(string value)
    {
        if(!DateOnly.TryParseExact(value,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var date))
            throw new InvalidDataException("Use a date in YYYY-MM-DD format.");
        return date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
    }

    private static string? Clean(string? value,int maximum)
    {
        var text=value?.Trim();
        if(text?.Length>maximum)throw new InvalidDataException($"Text exceeds {maximum} characters.");
        return string.IsNullOrEmpty(text)?null:text;
    }

    internal object ListPlayers(int page,int size,bool details)=>Access(db=>Page(db,
        details?"SELECT * FROM Pitchers ORDER BY name,id":"SELECT id,name,synthetic FROM Pitchers ORDER BY name,id",
        "SELECT COUNT(*) FROM Pitchers",page,size));
    internal object Overview()=>Access(db=>new {
        players=Scalar(db,null,"SELECT COUNT(*) FROM Pitchers;"),
        pitches=Scalar(db,null,"SELECT COUNT(*) FROM Pitches;"),
        recent=Read(Command(db,null,"SELECT s.*,p.name,p.synthetic FROM TrainingSessions s JOIN Pitchers p ON p.id=s.pitcherId ORDER BY s.date DESC,s.id DESC LIMIT 8")),
        records=Read(Command(db,null,"""
            SELECT p.pitcherId,x.name,p.source,m.comparisonKey,MAX(m.value) AS value,m.unit,COUNT(*) AS samples
            FROM Measurements m JOIN Pitches p ON p.id=m.pitchId JOIN Pitchers x ON x.id=p.pitcherId
            WHERE m.metric='AverageSpeedKmh' AND m.comparisonKey IS NOT NULL AND m.value IS NOT NULL
            GROUP BY p.pitcherId,p.source,m.comparisonKey,m.unit ORDER BY p.pitcherId,samples DESC LIMIT 12
            """))
    });

    internal long PutPlayer(long? id,PlayerProfile player)
    {
        string name=Clean(player.Name,100)??throw new InvalidDataException("Player name is required.");
        if(player.Age is <1 or >125 || player.HeightCm is <=0 or >300 || player.WeightKg is <=0 or >500 ||
            player.Hand is not (null or "" or "Left" or "Right"))
            throw new InvalidDataException("Invalid age, height, weight or throwing hand.");
        var photo=Clean(player.Photo,1_400_000);
        if(photo!=null)
        {
            var pieces=photo.Split(',',2);
            if(pieces.Length!=2 || pieces[0] is not ("data:image/png;base64" or "data:image/jpeg;base64" or "data:image/webp;base64"))
                throw new InvalidDataException("Choose a PNG, JPEG or WebP image under 1 MiB.");
            var bytes=Convert.FromBase64String(pieces[1]);
            if(bytes.Length==0||bytes.Length>1024*1024)throw new InvalidDataException("Profile image exceeds 1 MiB.");
        }
        return Access(db=>
        {
            (string,object?)[] values={("name",name),("team",Clean(player.Team,100)),("age",player.Age),("height",player.HeightCm),
                ("weight",player.WeightKg),("hand",Clean(player.Hand,8)),("style",Clean(player.PitchStyle,100)),("photo",photo),
                ("notes",Clean(player.Notes,5000)),("synthetic",player.Synthetic?1:0)};
            if(!id.HasValue)return (long)Scalar(db,null,"""
                INSERT INTO Pitchers(name,team,age,heightCm,weightKg,hand,pitchStyle,photo,notes,synthetic)
                VALUES($name,$team,$age,$height,$weight,$hand,$style,$photo,$notes,$synthetic) RETURNING id
                """,values)!;
            if(Run(db,null,"""
                UPDATE Pitchers SET name=$name,team=$team,age=$age,heightCm=$height,weightKg=$weight,hand=$hand,pitchStyle=$style,
                photo=$photo,notes=$notes,synthetic=$synthetic WHERE id=$id
                """,values.Append(("id",id.Value)).ToArray())==0)throw new FileNotFoundException();
            return id.Value;
        });
    }

    internal long AddSession(PlayerSession session)=>Access(db=>(long)Scalar(db,null,"""
        INSERT INTO TrainingSessions(pitcherId,date,title,notes) VALUES($player,$date,$title,$notes) RETURNING id
        """,("player",session.PitcherId),("date",Date(session.Date)),("title",Clean(session.Title,140)??throw new InvalidDataException("Session title is required.")),
        ("notes",Clean(session.Notes,5000)))!);
    internal object Sessions(long player,int page,int size)=>Access(db=>Page(db,
        "SELECT * FROM TrainingSessions WHERE pitcherId=$player ORDER BY date DESC,id DESC",
        "SELECT COUNT(*) FROM TrainingSessions WHERE pitcherId=$player",page,size,("player",player)));

    internal int Remove(string kind,long id)=>Access(db=>
    {
        var sql=kind switch {
            "player"=>"DELETE FROM Pitchers WHERE id=$id",
            "session"=>"DELETE FROM TrainingSessions WHERE id=$id",
            "pitch"=>"DELETE FROM Pitches WHERE id=$id",
            "goal"=>"DELETE FROM PersonalGoals WHERE id=$id",
            _=>throw new ArgumentException("Unsupported deletion.")
        };
        using var tx=db.BeginTransaction();
        int count=Run(db,tx,sql,("id",id));
        Run(db,tx,"DELETE FROM AnalysisSnapshots WHERE NOT EXISTS(SELECT 1 FROM Pitches WHERE snapshotId=AnalysisSnapshots.id)");
        tx.Commit();
        return count;
    });

    internal object PitchPage(long player,long? session,int page,int size)=>Access(db=>Page(db,"""
        SELECT p.id,p.pitcherId,p.sessionId,p.date,p.pitchType,p.notes,p.slot,p.source,p.engine,v.fileName,s.title AS session
        FROM Pitches p LEFT JOIN VideoFiles v ON v.pitchId=p.id LEFT JOIN TrainingSessions s ON s.id=p.sessionId
        WHERE p.pitcherId=$player AND ($session IS NULL OR p.sessionId=$session) ORDER BY p.date DESC,p.id DESC
        ""","SELECT COUNT(*) FROM Pitches WHERE pitcherId=$player AND ($session IS NULL OR sessionId=$session)",
        page,size,("player",player),("session",session)));

    private static object Page(SqliteConnection db,string select,string count,int page,int size,params (string,object?)[] parameters)
    {
        size=Math.Clamp(size,1,100);
        page=Math.Clamp(page,1,1_000_000);
        var values=parameters.Concat(new (string,object?)[]{("size",size),("skip",(page-1)*size)}).ToArray();
        return new { page,size,total=Scalar(db,null,count,parameters),items=Read(Command(db,null,select+" LIMIT $size OFFSET $skip",values)) };
    }

    internal object Pitch(long id)=>Access(db=>
    {
        var row=Read(Command(db,null,"""
            SELECT p.*,v.fileName,v.filePath,v.sha256,c.payload AS calibration,x.payload AS snapshot
            FROM Pitches p LEFT JOIN VideoFiles v ON v.pitchId=p.id LEFT JOIN CalibrationSettings c ON c.pitchId=p.id
            LEFT JOIN AnalysisSnapshots x ON x.id=p.snapshotId WHERE p.id=$id
            """,("id",id))).SingleOrDefault()??throw new FileNotFoundException();
        return new {record=row,measurements=Read(Command(db,null,"SELECT * FROM Measurements WHERE pitchId=$id ORDER BY metric",("id",id)))};
    });

    internal IReadOnlyList<SaveOutcome> Save(IReadOnlyList<PitchSource> sources)
    {
        if(sources.Count==0)throw new InvalidDataException("Select pitches to save.");
        // Hash local video references before acquiring the write lock.
        var inputs=sources.Select(source=>
        {
            string? file=LocalVideoPath(source.Pitch.VideoPath);
            string? hash=Digest(source.Hash);
            if(file!=null)
            {
                string actual=HashFile(file);
                if(hash!=null && hash!=actual)throw new InvalidDataException("Video bytes differ from the analyzed clip.");
                hash=actual;
            }
            return (source,file,hash);
        }).ToArray();
        return Access(db=>
        {
            using var tx=db.BeginTransaction();
            var rows=inputs.Select(input=>InsertPitch(db,tx,input.source,input.file,input.hash)).ToList();
            tx.Commit();
            return rows;
        });
    }

    private static SaveOutcome InsertPitch(SqliteConnection db,SqliteTransaction tx,PitchSource input,string? path,string? hash)
    {
        var req=input.Pitch;
        var document=input.Dashboard;
        string slot=req.Slot??"A";
        if(slot is not ("A" or "B"))throw new InvalidDataException("Slot must be A or B.");
        var data=document==null?null:slot=="A"?document.a:document.b;
        string source=req.Synthetic||data?.source=="Synthetic"?"Synthetic":data?.source??"ImportedCsv";
        if(Scalar(db,tx,"SELECT synthetic FROM Pitchers WHERE id=$id",("id",req.PitcherId)) is long synthetic && synthetic!=0)source="Synthetic";
        string key=hash!=null?"video:"+hash:input.ImportKey??(document?.analysisId+":"+slot);
        if(string.IsNullOrEmpty(key)||key==":A"||key==":B")throw new InvalidDataException("Analysis is unavailable.");
        object? id=Scalar(db,tx,"SELECT id FROM Pitches WHERE pitcherId=$player AND sourceKey=$key",("player",req.PitcherId),("key",key));
        if(id is long existing)return new(existing,false);
        object? snapshot=null;
        if(document!=null)
        {
            var payload=DashboardJson.Write(document);
            string snapshotKey=document.analysisId+":"+Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(payload)));
            if(Scalar(db,tx,"""
                SELECT p.id FROM Pitches p JOIN AnalysisSnapshots x ON x.id=p.snapshotId
                WHERE x.externalId=$key AND p.pitcherId=$player AND p.slot=$slot
                """,("key",snapshotKey),("player",req.PitcherId),("slot",slot)) is long sameSnapshot)return new(sameSnapshot,false);
            Run(db,tx,"INSERT OR IGNORE INTO AnalysisSnapshots(externalId,payload) VALUES($key,$payload)",("key",snapshotKey),("payload",payload));
            snapshot=Scalar(db,tx,"SELECT id FROM AnalysisSnapshots WHERE externalId=$key",("key",snapshotKey));
        }
        long pitchId=(long)Scalar(db,tx,"""
            INSERT INTO Pitches(pitcherId,sessionId,date,pitchType,notes,sourceKey,slot,source,engine,snapshotId)
            VALUES($player,$session,$date,$type,$notes,$key,$slot,$source,$engine,$snapshot) RETURNING id
            """,("player",req.PitcherId),("session",req.SessionId),("date",Date(req.Date)),("type",Clean(req.PitchType,40)??"미분류"),
            ("notes",Clean(req.Notes,5000)),("key",key),("slot",slot),("source",source),("engine",document?.analysisEngine??"Unknown"),
            ("snapshot",snapshot))!;
        Run(db,tx,"INSERT INTO VideoFiles VALUES($pitch,$name,$path,$hash)",("pitch",pitchId),
            ("name",path!=null?Path.GetFileName(path):DashboardBuilder.SafeName(data?.videoFileName??"")),("path",path),("hash",hash));
        if(data!=null)Run(db,tx,"INSERT INTO CalibrationSettings VALUES($pitch,$view,$camera,$clock,$scale,$payload)",
            ("pitch",pitchId),("view",data.captureQuality?.cameraView),("camera",data.cameraId),("clock",data.clockBasis),
            ("scale",data.captureScale),("payload",JsonSerializer.Serialize(new {input.Settings,input.Calibration,
                capture=data.captureQuality==null?null:DashboardJson.Write(data.captureQuality)})));
        if(document?.coaching is { } report)Run(db,tx,"INSERT INTO CoachingReports VALUES($pitch,$payload)",
            ("pitch",pitchId),("payload",DashboardJson.Write(report)));
        var values=input.Csv??Measurements(document!,data!,slot,source).ToArray();
        using var cmd=Command(db,tx,"INSERT INTO Measurements VALUES($pitch,$metric,$value,$unit,$status,$evidence,$method,$basis,$key,$reason)",
            ("pitch",pitchId),("metric",null),("value",null),("unit",null),("status",null),("evidence",null),("method",null),("basis",null),("key",null),("reason",null));
        foreach(var v in values)
        {
            object?[] fields={v.Metric,v.Value,v.Unit,v.Status,v.Evidence,v.Method,v.Basis,v.ComparisonKey,v.Reason};
            for(int i=0;i<fields.Length;i++)cmd.Parameters[i+1].Value=fields[i]??DBNull.Value;
            cmd.ExecuteNonQuery();
        }
        return new(pitchId,true);
    }

    internal static string? Digest(string? text)=>text?.Length==64 && text.All(Uri.IsHexDigit)?text.ToLowerInvariant():null;
    internal static string HashFile(string file)
    {
        using var stream=File.OpenRead(file);
        return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
    }
    private static string? LocalVideoPath(string? value)
    {
        value=Clean(value,2048);
        if(value==null)return null;
        if(!Path.IsPathFullyQualified(value)||value.StartsWith("\\",StringComparison.Ordinal)||
            !new[]{".mp4",".mov",".m4v",".webm"}.Contains(Path.GetExtension(value),StringComparer.OrdinalIgnoreCase))
            throw new InvalidDataException("Select an absolute local video file path (MP4, MOV, M4V or WebM).");
        return Path.GetFullPath(value);
    }
    internal void LinkVideo(long pitch,string? file)
    {
        var path=LocalVideoPath(file);
        var hash=path==null?null:HashFile(path);
        Access(db=>
        {
            using var tx=db.BeginTransaction();
            var original=Scalar(db,tx,"SELECT sha256 FROM VideoFiles WHERE pitchId=$pitch",("pitch",pitch)) as string;
            if(original!=null && hash!=null && original!=hash)throw new InvalidDataException("The selected file is not the video previously analyzed.");
            if(Run(db,tx,"UPDATE VideoFiles SET filePath=$path,fileName=COALESCE($name,fileName),sha256=COALESCE(sha256,$hash) WHERE pitchId=$pitch",
                ("path",path),("name",path==null?null:Path.GetFileName(path)),("hash",hash),("pitch",pitch))==0)throw new FileNotFoundException();
            if(original==null&&hash!=null)Run(db,tx,"UPDATE Pitches SET sourceKey=$key WHERE id=$pitch",("key","video:"+hash),("pitch",pitch));
            tx.Commit();
            return true;
        });
    }
    internal string Video(long pitch)=>Access(db=>
    {
        var row=Read(Command(db,null,"SELECT filePath,sha256 FROM VideoFiles WHERE pitchId=$pitch",("pitch",pitch))).SingleOrDefault();
        string? file=LocalVideoPath(row?["filePath"] as string);
        if(file==null||!File.Exists(file))throw new FileNotFoundException();
        return file;
    });

    internal string? Cached(string key)=>Access(db=>Scalar(db,null,"SELECT payload FROM AnalysisCache WHERE cacheKey=$key",("key",key)) as string);
    internal void Cache(string key,string result)=>Access(db=>
    {
        using var tx=db.BeginTransaction();
        Run(db,tx,"INSERT OR REPLACE INTO AnalysisCache VALUES($key,$result,$at)",("key",key),("result",result),("at",DateTime.UtcNow.ToString("O")));
        Run(db,tx,"DELETE FROM AnalysisCache WHERE accessed<$cutoff",("cutoff",DateTime.UtcNow.AddDays(-14).ToString("O")));
        tx.Commit();
        return true;
    });
}
