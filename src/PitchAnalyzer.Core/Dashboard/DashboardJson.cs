using System;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;

namespace PitchAnalyzer.Core.Dashboard
{
    public static class DashboardJson
    {
        public static string Write<T>(T value)
        {using(var stream=new MemoryStream()){new DataContractJsonSerializer(typeof(T)).WriteObject(stream,value);return Encoding.UTF8.GetString(stream.ToArray());}}
        public static T Parse<T>(string json)
        {
            try{using(var stream=new MemoryStream(Encoding.UTF8.GetBytes(json)))return (T)new DataContractJsonSerializer(typeof(T)).ReadObject(stream)!;}
            catch(SerializationException ex){throw new InvalidDataException("지원하지 않거나 잘못된 분석 JSON입니다.",ex);}
        }
        public static T Clone<T>(T value)=>Parse<T>(Write(value));
        public static DashboardDocument Read(string json){var d=Parse<DashboardDocument>(json);Validate(d);return d;}
        public static void Validate(DashboardDocument d)
        {
            if(d==null||d.schemaVersion!=1||!Guid.TryParseExact(d.analysisId,"N",out _)||d.a==null||d.b==null||d.metrics==null||d.metrics.Count!=46||
                d.metrics.Any(m=>m==null)||d.metrics.Select(m=>m.id).Distinct().Count()!=46||d.a.poseValues==null||d.b.poseValues==null||d.a.ballValues==null||d.b.ballValues==null||d.a.poseValues.Count!=30||d.b.poseValues.Count!=30||d.a.ballValues.Count!=16||d.b.ballValues.Count!=16||d.charts==null||d.syncModes==null)
                throw new InvalidDataException("대시보드 스키마 버전 또는 30+16 항목 구성이 유효하지 않습니다.");
            foreach(var s in new[]{d.a,d.b})
            {
                if(s.captureScale<=0||double.IsNaN(s.captureScale)||double.IsInfinity(s.captureScale)||s.events==null||s.frames==null||s.diagnostics==null||!Finite(s.timestampOrigin))throw new InvalidDataException("시간 기준이 유효하지 않습니다.");
                double time=-1;int frame=-1;
                foreach(var f in s.frames){if(f==null||f.frame<=frame||f.playbackTime<0||f.playbackTime<=time||!Finite(f.playbackTime)||!Finite(f.analysisTime))throw new InvalidDataException("타임스탬프/프레임 순서가 유효하지 않습니다.");frame=f.frame;time=f.playbackTime;}
                foreach(var e in s.events)if(e==null||e.time.HasValue&&!Finite(e.time.Value)||e.playbackTime.HasValue&&!Finite(e.playbackTime.Value))throw new InvalidDataException("Invalid event time.");
                foreach(var v in s.poseValues.Concat(s.ballValues))ValidateValue(v);
            }
            var expectedPose=Enum.GetNames(typeof(Models.Metric));var expectedBall=Enum.GetNames(typeof(BallTracking.BallMetric));
            if(d.metrics.Count(m=>m.group=="pose"&&expectedPose.Contains(m.id))!=30||d.metrics.Count(m=>m.group=="ball"&&expectedBall.Contains(m.id))!=16)throw new InvalidDataException("Unknown metric IDs.");
            foreach(var m in d.metrics)foreach(var v in new[]{m.a,m.b,m.difference})ValidateValue(v);
            if(d.beforeCorrection!=null)
            {
                if(d.beforeCorrection.Count!=46||d.beforeCorrection.Any(m=>m==null)||
                    !d.beforeCorrection.Select(m=>m.id).SequenceEqual(d.metrics.Select(m=>m.id)))
                    throw new InvalidDataException("Invalid baseline measurements.");
                foreach(var m in d.beforeCorrection)foreach(var v in new[]{m.a,m.b,m.difference})ValidateValue(v);
            }
            foreach(var c in d.charts){if(c==null||c.series==null)throw new InvalidDataException("Invalid chart.");foreach(var s in c.series){if(s==null||s.points==null)throw new InvalidDataException("Invalid series.");foreach(var p in s.points)if(p==null||!Finite(p.x)||p.y.HasValue&&!Finite(p.y.Value))throw new InvalidDataException("그래프 값이 유한하지 않습니다.");}}
            foreach(var p in d.syncModes)if(p==null||p.samples==null||!Finite(p.minimum)||!Finite(p.maximum)||!Finite(p.rateMultiplierB)||p.rateMultiplierB<=0||p.samples.Any(s=>s==null||!Finite(s.position)||s.timeA.HasValue&&!Finite(s.timeA.Value)||s.timeB.HasValue&&!Finite(s.timeB.Value)))throw new InvalidDataException("Invalid synchronization plan.");
            if(d.coaching!=null)ValidateCoaching(d.coaching);
        }
        private static void ValidateCoaching(CoachingReport c)
        {
            bool Valid(double? value)=>!value.HasValue||Finite(value.Value);
            foreach(var slot in new[]{c.a,c.b})
            {
                if(slot==null||slot.frames==null||slot.phases==null||slot.findings==null||
                    !Valid(slot.anchorX)||!Valid(slot.anchorY)||!Valid(slot.bodyScale)||!Finite(slot.aspect)||
                    slot.frames.Any(f=>f==null||!Finite(f.playbackTime)||f.points==null||
                        f.points.Any(p=>p==null||!Finite(p.x)||!Finite(p.y)))||
                    slot.phases.Any(p=>p==null||!Valid(p.duration)||p.features==null||
                        p.features.Any(f=>f==null||!Valid(f.first)||!Valid(f.last)||!Valid(f.peak)||!Valid(f.change))))
                    throw new InvalidDataException("Invalid coaching sequence.");
            }
            if(c.comparisons==null||c.candidates==null||c.candidates.Count>3||c.limitations==null||
                c.comparisons.Concat(c.candidates).Concat(c.a.findings).Concat(c.b.findings)
                    .Any(f=>f==null||!Valid(f.valueA)||!Valid(f.valueB)||!Valid(f.difference)||!Valid(f.evidence)))
                throw new InvalidDataException("Invalid coaching finding.");
        }
        private static void ValidateValue(DisplayValue v){if(v==null||v.value.HasValue&&!Finite(v.value.Value)||v.confidence.HasValue&&(!Finite(v.confidence.Value)||v.confidence<0||v.confidence>1))throw new InvalidDataException("Invalid measurement.");}
        private static bool Finite(double v)=>!double.IsNaN(v)&&!double.IsInfinity(v);
        public static DashboardDocument PublicReport(DashboardDocument d)
        {
            var copy=Clone(d);copy.title="Pitch comparison";copy.shareOnly=true;
            copy.a.videoFileName="Video A";copy.b.videoFileName="Video B";
            // Camera IDs can contain user names/paths; only the comparability warning is shared.
            copy.a.cameraId=copy.b.cameraId="";
            copy.a.diagnostics.Clear();copy.b.diagnostics.Clear();
            foreach(var m in copy.metrics)foreach(var v in new[]{m.a,m.b,m.difference})v.basis="";
            if(copy.beforeCorrection!=null)
                foreach(var m in copy.beforeCorrection)foreach(var v in new[]{m.a,m.b,m.difference})v.basis="";
            copy.a.poseValues.Clear();copy.a.poseValues.AddRange(copy.metrics.Where(m=>m.group=="pose").Select(m=>m.a));
            copy.b.poseValues.Clear();copy.b.poseValues.AddRange(copy.metrics.Where(m=>m.group=="pose").Select(m=>m.b));
            copy.a.ballValues.Clear();copy.a.ballValues.AddRange(copy.metrics.Where(m=>m.group=="ball").Select(m=>m.a));
            copy.b.ballValues.Clear();copy.b.ballValues.AddRange(copy.metrics.Where(m=>m.group=="ball").Select(m=>m.b));
            copy.a.ballComparisonBasis=copy.b.ballComparisonBasis="";
            if(copy.coaching!=null)
            {
                copy.coaching.a.frames.Clear();copy.coaching.b.frames.Clear();
                copy.coaching.overlayAllowed=copy.coaching.videoOverlayAllowed=false;
                copy.coaching.overlayReason="공유 리포트에는 근거 프레임 번호가 포함됩니다.";
            }
            return copy;
        }
    }
    public sealed class AnalysisHistoryStore
    {
        private readonly string root;
        public AnalysisHistoryStore(string directory){root=Path.GetFullPath(directory);Directory.CreateDirectory(root);}
        private string PathFor(string id){if(!Guid.TryParseExact(id,"N",out _))throw new InvalidDataException("Invalid analysis ID.");return Path.Combine(root,id+".json");}
        public void Save(AnalysisRecord record)
        {
            DashboardJson.Validate(record.dashboard);
            if(record.schemaVersion!=1||record.analysisId!=record.dashboard.analysisId)throw new InvalidDataException("History version or ID mismatch.");
            string path=PathFor(record.analysisId),temporary=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            File.WriteAllText(temporary,DashboardJson.Write(record),new UTF8Encoding(false));
            if(File.Exists(path)){File.Replace(temporary,path,null);}else File.Move(temporary,path);
        }
        public AnalysisRecord Load(string id)
        {
            var r=DashboardJson.Parse<AnalysisRecord>(File.ReadAllText(PathFor(id),Encoding.UTF8));
            if(r==null||r.schemaVersion!=1||r.analysisId!=id||r.dashboard==null||r.dashboard.analysisId!=id)throw new InvalidDataException("Unsupported history version or ID mismatch.");DashboardJson.Validate(r.dashboard);return r;
        }
        public string[] ListIds()=>Directory.EnumerateFiles(root,"*.json").Select(Path.GetFileNameWithoutExtension).Where(id=>Guid.TryParseExact(id,"N",out _)).OrderByDescending(id=>File.GetLastWriteTimeUtc(PathFor(id!))).Select(id=>id!).ToArray();
    }
}
