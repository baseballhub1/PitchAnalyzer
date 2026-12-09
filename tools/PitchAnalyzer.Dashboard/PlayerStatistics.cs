using System.Globalization;
using System.Text;
using System.Text.Json;
using Microsoft.VisualBasic.FileIO;
using PitchAnalyzer.Core.Dashboard;

internal sealed partial class PlayerDatabase
{
    private static readonly HashSet<string> Timing=new(StringComparer.Ordinal) {
        "TotalTime","TimeToEstimatedRelease","TimeToPeakLegLift","PeakLegLiftToFootPlant",
        "FootPlantToEstimatedRelease","TimeToMaxAnkleHeight","TimeToMaxKneeHeight","ReleaseToEnd"
    };
    private static readonly string[] TrendMetrics={"AverageSpeedKmh","InitialSpeedKmh","TotalTime","RelativeStride","MaxKneeHeight",
        "EstimatedReleaseHeight","EstimatedReleaseElbowAngle","EstimatedReleaseTorsoTilt","ReleaseShoulderLineAngle",
        "FootPlantKneeAngle","PeakLegLiftToFootPlant","FootPlantToEstimatedRelease","ReleaseImageX","ReleaseImageY"};

    private static IEnumerable<StoredMeasurement> Measurements(DashboardDocument doc,DashboardSlot data,string slot,string source)
    {
        foreach(var row in doc.metrics)
        {
            var v=slot=="A"?row.a:row.b;
            bool speed=row.id.StartsWith("AverageSpeed",StringComparison.Ordinal)||row.id.StartsWith("InitialSpeed",StringComparison.Ordinal);
            bool time=Timing.Contains(row.id);
            bool image=row.group=="pose"&&(v.unit is "%" or "°" or "deg" or "norm" or "image heights");
            bool eligible=doc.analysisEngine==EngineVersion&&v.value.HasValue&&v.status=="Measured"&&v.confidence>=.70&&!v.manual;
            string method=v.manual?"Manual":speed||row.id.Contains("Release",StringComparison.Ordinal)?"Estimated":doc.filtered?"Filtered2D":"Observed";
            string? key=null;
            if(eligible)
            {
                if(speed&&!string.IsNullOrWhiteSpace(data.ballComparisonBasis)&&!string.IsNullOrWhiteSpace(v.basis))
                    key=JsonSerializer.Serialize(new[]{source,EngineVersion,"conditional-speed",data.ballComparisonBasis,v.basis,v.unit});
                if(time&&!string.IsNullOrWhiteSpace(data.clockBasis))key=TimeKey(source,data,v.unit,method);
                if(image)key=ProjectionKey(source,data,v.basis,v.unit,method);
            }
            yield return new(row.id,v.value,v.unit,v.status,v.confidence,method,v.basis,key,
                key!=null?v.reason:doc.analysisEngine!=EngineVersion?"분석 엔진 버전 또는 측정 조건 미확인":Exclusion(v.reason,v.value.HasValue,eligible));
        }
        var coaching=slot=="A"?doc.coaching?.a:doc.coaching?.b;
        if(coaching==null)yield break;
        foreach(var phase in coaching.phases)
        {
            var valid=doc.analysisEngine==EngineVersion&&phase.duration.HasValue&&phase.evidence>=.70;
            yield return new($"Phase.{phase.id}.Duration",phase.duration,"s",valid?"Measured":"Unavailable",phase.evidence,
                "EventDuration",phase.basis,valid?TimeKey(source,data,"s","EventDuration"):null,
                valid?"":Exclusion(phase.reason,phase.duration.HasValue,false));
            foreach(var f in phase.features)
            {
                var observed=doc.analysisEngine==EngineVersion&&f.change.HasValue&&f.evidence>=.70&&f.coverage>=.50;
                var key=observed?ProjectionKey(source,data,f.basis,f.unit,f.state):null;
                yield return new($"Phase.{phase.id}.{f.id}.Change",f.change,f.unit,observed?"Measured":"Unavailable",
                    f.evidence,f.state,f.basis,key,key!=null?"":Exclusion(f.reason,f.change.HasValue,observed));
            }
        }
    }
    private static string TimeKey(string source,DashboardSlot data,string unit,string method)=>
        JsonSerializer.Serialize(new[]{source,EngineVersion,data.clockBasis,data.coordinateMode,method,unit});
    private static string? ProjectionKey(string source,DashboardSlot data,string basis,string unit,string method)
    {
        if(string.IsNullOrWhiteSpace(data.cameraId)||data.captureQuality==null||
            data.captureQuality.cameraView is not ("Front" or "Rear" or "Side" or "Oblique")||
            data.captureQuality.cameraMotionDetected||data.hand is "" or "Unspecified")return null;
        return JsonSerializer.Serialize(new[]{source,EngineVersion,data.cameraId,data.captureQuality.cameraView,data.hand,
            data.coordinateMode,basis,unit,method});
    }
    private static string Exclusion(string? reason,bool present,bool eligible)=>
        !string.IsNullOrWhiteSpace(reason)?reason:!present?"측정값 없음":!eligible?"근거 부족 또는 수동 좌표":"촬영·보정 조건을 확인할 수 없음";

    internal sealed record NumericSummary(int Count,double Mean,double Min,double Max,double Median,double Q1,double Q3,
        double? StandardDeviation,bool ConsistencyReady);
    internal static NumericSummary? Summarize(IEnumerable<double> input)
    {
        var x=input.Where(double.IsFinite).Order().ToArray();
        if(x.Length==0)return null;
        double average=x.Average();
        double Quantile(double q)
        {
            double i=(x.Length-1)*q;
            int low=(int)i,high=(int)Math.Ceiling(i);
            return x[low]+(x[high]-x[low])*(i-low);
        }
        return new(x.Length,average,x[0],x[^1],Quantile(.5),Quantile(.25),Quantile(.75),
            x.Length<2?null:Math.Sqrt(x.Sum(value=>Math.Pow(value-average,2))/(x.Length-1)),x.Length>=3);
    }
    private sealed record StatPoint(long Id,string Date,long? SessionId,string? Session,double? Value,string? Key,string Unit,string Reason);
    private static List<StatPoint> Series(Microsoft.Data.Sqlite.SqliteConnection db,long player,long? session,string metric,string from,string to)
    {
        using var command=Command(db,null,"""
            SELECT p.id,p.date,p.sessionId,s.title,m.value,m.comparisonKey,m.unit,m.reason
            FROM Pitches p LEFT JOIN TrainingSessions s ON s.id=p.sessionId
            LEFT JOIN Measurements m ON m.pitchId=p.id AND m.metric=$metric
            WHERE p.pitcherId=$player AND ($session IS NULL OR p.sessionId=$session) AND p.date BETWEEN $from AND $to
            ORDER BY p.date,p.id
            """,("player",player),("session",session),("metric",metric),("from",from),("to",to));
        using var reader=command.ExecuteReader();
        var result=new List<StatPoint>();
        while(reader.Read())result.Add(new(reader.GetInt64(0),reader.GetString(1),reader.IsDBNull(2)?null:reader.GetInt64(2),
            reader.IsDBNull(3)?null:reader.GetString(3),reader.IsDBNull(4)?null:reader.GetDouble(4),reader.IsDBNull(5)?null:reader.GetString(5),
            reader.IsDBNull(6)?"":reader.GetString(6),reader.IsDBNull(7)?"측정값 없음":reader.GetString(7)));
        return result;
    }
    private static StatPoint[] Sample(StatPoint[] points,int maximum=300)=>
        points.Length<=maximum?points:Enumerable.Range(0,maximum).Select(i=>points[(int)((long)i*(points.Length-1)/(maximum-1))]).ToArray();

    internal object Stats(long player,long? session,string? from,string? to,string? metric)
    {
        string start=Date(from??"0001-01-01"),end=Date(to??"9999-12-31");
        if(string.CompareOrdinal(start,end)>0)throw new InvalidDataException("The start date must precede the end date.");
        var selected=metric??"AverageSpeedKmh";
        if(selected.Length>120)throw new InvalidDataException("Invalid metric.");
        return Access(db=>
        {
            var values=Series(db,player,session,selected,start,end);
            var included=values.Where(x=>x.Value.HasValue&&x.Key!=null).GroupBy(x=>x.Key!).OrderByDescending(x=>x.Count()).ToArray();
            var latest=DateOnly.ParseExact(values.Count==0?end:values[^1].Date,"yyyy-MM-dd",CultureInfo.InvariantCulture);
            string split=latest.AddDays(-Math.Min(29,latest.DayNumber)).ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
            var groups=included.Select(g=>
            {
                var points=g.ToArray();
                var summary=Summarize(points.Select(x=>x.Value!.Value))!;
                return new {key=g.Key,unit=points[0].Unit,summary,points=Sample(points).Select(p=>new {
                    p.Id,p.Date,p.SessionId,p.Value,deviation=p.Value!.Value-summary.Mean }),
                    sessions=points.GroupBy(x=>new{x.SessionId,x.Session}).Select(s=>new{s.Key.SessionId,s.Key.Session,summary=Summarize(s.Select(x=>x.Value!.Value))}).Take(200),
                    recent=Summarize(points.Where(x=>string.CompareOrdinal(x.Date,split)>=0).Select(x=>x.Value!.Value)),
                    past=Summarize(points.Where(x=>string.CompareOrdinal(x.Date,split)<0).Select(x=>x.Value!.Value)),
                    consistency=points.GroupBy(x=>x.Date).Select(day=>new {date=day.Key,summary=Summarize(day.Select(p=>p.Value!.Value))})
                        .Where(day=>day.summary?.ConsistencyReady==true).TakeLast(300)
                };
            }).ToArray();
            var ys=Series(db,player,session,"ReleaseImageY",start,end).Where(y=>y.Value.HasValue&&y.Key!=null).ToDictionary(y=>y.Id);
            var paired=Series(db,player,session,"ReleaseImageX",start,end).Where(x=>x.Value.HasValue&&x.Key!=null&&ys.ContainsKey(x.Id))
                .GroupBy(x=>(x.Key,ys[x.Id].Key)).OrderByDescending(g=>g.Count()).Take(12).Select(g=>
                {
                    var samples=g.ToArray();
                    return new {keyX=g.Key.Item1,keyY=g.Key.Item2,x=Summarize(samples.Select(x=>x.Value!.Value)),
                        y=Summarize(samples.Select(x=>ys[x.Id].Value!.Value)),points=Sample(samples).Select(x=>new{x.Id,x.Date,x=x.Value,y=ys[x.Id].Value})};
                }).ToArray();
            var metrics=Read(Command(db,null,"""
                SELECT DISTINCT m.metric FROM Measurements m JOIN Pitches p ON p.id=m.pitchId WHERE p.pitcherId=$player ORDER BY m.metric
                """,("player",player))).Select(m=>(string)m["metric"]!).ToArray();
            return new {metric=selected,from=start,to=end,recentFrom=split,availableMetrics=TrendMetrics.Concat(metrics).Distinct(),
                total=values.Count,excluded=values.Count-included.Sum(x=>x.Count()),groups,
                exclusions=values.Where(x=>x.Key==null||!x.Value.HasValue).GroupBy(x=>x.Reason).Select(x=>new{reason=x.Key,count=x.Count()}),
                excludedRecords=values.Where(x=>x.Key==null||!x.Value.HasValue).TakeLast(100),release=paired};
        });
    }

    internal long AddGoal(GoalSave req)
    {
        string start=Date(req.Start),end=Date(req.End);
        if(string.CompareOrdinal(start,end)>0||req.Change<=0||!double.IsFinite(req.Change)||
            req.Operation is not ("IncreaseMean" or "ReduceDeviation"))throw new InvalidDataException("Invalid goal change or dates.");
        return Access(db=>
        {
            if(!Series(db,req.PitcherId,null,req.Metric,"0001-01-01",start)
                .Any(x=>x.Key==req.ComparisonKey&&x.Value.HasValue&&string.CompareOrdinal(x.Date,start)<0))
                throw new InvalidDataException("Select a compatible measurement group with baseline data before the goal start date.");
            return (long)Scalar(db,null,"""
                INSERT INTO PersonalGoals(pitcherId,title,metric,comparisonKey,operation,change,start,end)
                VALUES($player,$title,$metric,$key,$op,$change,$start,$end) RETURNING id
                """,("player",req.PitcherId),("title",Clean(req.Title,100)??throw new InvalidDataException("Goal title is required.")),
                ("metric",req.Metric),("key",req.ComparisonKey),("op",req.Operation),("change",req.Change),("start",start),("end",end))!;
        });
    }
    internal object Goals(long player)=>Access(db=>
    {
        string today=DateTime.Today.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
        return Read(Command(db,null,"SELECT * FROM PersonalGoals WHERE pitcherId=$id ORDER BY id DESC",("id",player))).Select(row=>
        {
            string start=(string)row["start"]!,end=(string)row["end"]!;
            var x=Series(db,player,null,(string)row["metric"]!,"0001-01-01",string.CompareOrdinal(today,end)<0?today:end)
                .Where(p=>p.Key==(string)row["comparisonKey"]!&&p.Value.HasValue).ToArray();
            var before=Summarize(x.Where(p=>string.CompareOrdinal(p.Date,start)<0).Select(p=>p.Value!.Value));
            var current=Summarize(x.Where(p=>string.CompareOrdinal(p.Date,start)>=0).Select(p=>p.Value!.Value));
            bool increase=(string)row["operation"]! == "IncreaseMean";
            double? initial=increase?before?.Mean:before?.ConsistencyReady==true?before.StandardDeviation:null;
            double? latest=increase?current?.Mean:current?.ConsistencyReady==true?current.StandardDeviation:null;
            double? delta=increase?latest-initial:initial-latest;
            double target=Convert.ToDouble(row["change"],CultureInfo.InvariantCulture);
            return new {goal=row,baseline=initial,current=latest,baselineCount=before?.Count??0,currentCount=current?.Count??0,
                progress=delta.HasValue?Math.Clamp(delta.Value/target,0,1):(double?)null,achieved=delta>=target,unit=x.FirstOrDefault()?.Unit};
        }).ToArray();
    });

    internal string ExportPlayer(long player)=>Access(db=>
    {
        using var command=Command(db,null,"""
            SELECT p.id,p.date,x.name,s.title,p.pitchType,p.source,p.engine,m.metric,m.value,m.unit,m.status,m.evidence,
              m.method,m.basis,m.comparisonKey,m.reason,p.notes
            FROM Pitches p JOIN Pitchers x ON x.id=p.pitcherId LEFT JOIN TrainingSessions s ON s.id=p.sessionId
              JOIN Measurements m ON m.pitchId=p.id WHERE p.pitcherId=$id ORDER BY p.date,p.id,m.metric
            """,("id",player));
        using var reader=command.ExecuteReader();
        var file=Path.GetTempFileName();
        try
        {
            using var writer=new StreamWriter(file,false,new UTF8Encoding(true));
            writer.WriteLine("PitchId,Date,Player,Session,PitchType,Source,Engine,Metric,Value,Unit,Status,Evidence,Method,Basis,Condition,Reason,Notes");
            while(reader.Read())
                writer.WriteLine(string.Join(",",Enumerable.Range(0,reader.FieldCount).Select(i=>CsvCell(reader.IsDBNull(i)?null:reader.GetValue(i)))));
            return file;
        }
        catch {File.Delete(file);throw;}
    });
    private static string CsvCell(object? value)
    {
        string text=Convert.ToString(value,CultureInfo.InvariantCulture)??"";
        var trimmed=text.TrimStart();
        if(value is string && trimmed.Length>0 && "=+-@".Contains(trimmed[0]))text="'"+text;
        return "\""+text.Replace("\"","\"\"")+"\"";
    }
    internal static IReadOnlyList<StoredMeasurement> ReadLegacyCsv(string text,string slot)
    {
        using var parser=new TextFieldParser(new StringReader(text.TrimStart('\uFEFF'))){HasFieldsEnclosedInQuotes=true};
        parser.SetDelimiters(",");
        var header=parser.ReadFields()??throw new InvalidDataException("CSV header is missing.");
        int Index(string name)=>Array.IndexOf(header,name);
        if(new[]{"Metric","Slot","Value","Unit","Status","EvidenceScore"}.Any(name=>Index(name)<0) || slot is not ("A" or "B"))
            throw new InvalidDataException("Use a legacy PitchAnalyzer metrics CSV and slot A or B.");
        var rows=new List<StoredMeasurement>();
        while(!parser.EndOfData)
        {
            var fields=parser.ReadFields()!;
            if(fields.Length!=header.Length)throw new InvalidDataException("Unexpected CSV column count.");
            if(fields[Index("Slot")]!=slot)continue;
            double? Number(string name)
            {
                string val=fields[Index(name)];
                if(string.IsNullOrWhiteSpace(val))return null;
                if(double.TryParse(val,NumberStyles.Float,CultureInfo.InvariantCulture,out double x)&&double.IsFinite(x))return x;
                throw new InvalidDataException($"Invalid {name} value.");
            }
            double? score=Number("EvidenceScore");
            if(score is <0 or >1)throw new InvalidDataException("Invalid evidence score.");
            rows.Add(new(fields[Index("Metric")],Number("Value"),fields[Index("Unit")],fields[Index("Status")],
                score,"ImportedCsv","",null,"Legacy CSV lacks complete calibration and timing provenance."));
        }
        if(rows.Count!=46||rows.Select(r=>r.Metric).Distinct().Count()!=46)throw new InvalidDataException("Expected 46 unique measurements for the selected slot.");
        return rows;
    }
}
