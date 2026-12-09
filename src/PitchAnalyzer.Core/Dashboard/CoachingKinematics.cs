using System;
using System.Collections.Generic;
using System.Linq;
using PitchAnalyzer.Core.Models;
using PitchAnalyzer.Core.Utilities;

namespace PitchAnalyzer.Core.Dashboard
{
    internal static class CoachingKinematics
    {
        internal const double MinimumEvidence = .7;
        internal static readonly (string Id, string Label, string Unit, string Joint)[] Features =
        {
            ("kneeHeight","앞무릎 높이","%","frontKnee"), ("stride","발목 간 보폭 투영","torso","ankle"),
            ("shoulderLine","어깨선 방향","°","shoulder"), ("pelvisLine","골반선 방향","°","hip"),
            ("torso","몸통 기울기","°","shoulder"), ("elbowHeight","투구측 팔꿈치 상대 높이","torso","throwElbow"),
            ("elbow","투구측 팔꿈치 각도","°","throwElbow"), ("shoulder","투구측 어깨 투영 각도","°","shoulder"),
            ("headX","머리 수평 이동","torso","nose"), ("headY","머리 수직 이동","torso","nose"),
            ("wristX","릴리스 손목 수평 위치","torso","throwWrist"), ("wristY","릴리스 손목 수직 위치","torso","throwWrist"),
            ("frontKnee","앞다리 무릎 각도","°","frontKnee"), ("balance","발목 중심 대비 골반 수평 위치","torso","hip"),
            ("elbowAsymmetry","투구측·글러브측 팔꿈치 높이 차이","torso","throwElbow")
        };

        internal static (CoachingSlot Slot, List<Sample> Samples) Extract(PitchAnalysis pitch, PoseVideo video,
            DashboardSlot dashboard, bool filtered)
        {
            var metadata = video.Metadata;
            var hand = metadata.ThrowingHand;
            var result = new CoachingSlot { hand = hand.ToString(), rotation=metadata.ClockwiseRotationToUprightDegrees,
                sourceMirrored=metadata.HorizontallyMirroredAfterRotation };
            int h = metadata.ClockwiseRotationToUprightDegrees % 180 == 0 ? metadata.Height : metadata.Width;
            int w = metadata.ClockwiseRotationToUprightDegrees % 180 == 0 ? metadata.Width : metadata.Height;
            if (h <= 0 || w <= 0) return (result, new List<Sample>());
            result.aspect = (double)w/h;
            var frames = filtered ? pitch.FilteredCoachingFrames : pitch.RawCoachingFrames;
            var metrics = filtered ? pitch.Filtered : pitch.Raw;
            result.releaseFrame = Event(PitchingPhase.EstimatedRelease)?.FrameNumber;
            var motion = (filtered ? pitch.FilteredMotion : pitch.RawMotion).ToDictionary(m => m.FrameNumber);
            var stamps = dashboard.frames.ToDictionary(f => f.frame);
            bool right = hand == ThrowingHand.Right;
            LandmarkType Side(LandmarkType l, LandmarkType r) => right ? r : l;
            LandmarkType Lead(LandmarkType l, LandmarkType r) => right ? l : r;
            var shoulder = Side(LandmarkType.LeftShoulder,LandmarkType.RightShoulder);
            var elbow = Side(LandmarkType.LeftElbow,LandmarkType.RightElbow);
            var wrist = Side(LandmarkType.LeftWrist,LandmarkType.RightWrist);
            var hip = Side(LandmarkType.LeftHip,LandmarkType.RightHip);
            var knee = Lead(LandmarkType.LeftKnee,LandmarkType.RightKnee);
            var frontHip = Lead(LandmarkType.LeftHip,LandmarkType.RightHip);
            var frontAnkle = Lead(LandmarkType.LeftAnkle,LandmarkType.RightAnkle);
            var gloveElbow = Lead(LandmarkType.LeftElbow,LandmarkType.RightElbow);
            var gloveShoulder = Lead(LandmarkType.LeftShoulder,LandmarkType.RightShoulder);
            var independent = new[] { LandmarkType.Nose, LandmarkType.LeftShoulder, LandmarkType.RightShoulder,
                LandmarkType.LeftElbow, LandmarkType.RightElbow, LandmarkType.LeftWrist, LandmarkType.RightWrist,
                LandmarkType.LeftHip, LandmarkType.RightHip, LandmarkType.LeftKnee, LandmarkType.RightKnee,
                LandmarkType.LeftAnkle, LandmarkType.RightAnkle };
            var samples = new List<Sample>();
            PitchingEvent? Event(PitchingPhase p) => metrics.Events.TryGetValue(p,out var e) && e.Success ? e : null;
            int? preferred = Event(PitchingPhase.Ready)?.FrameNumber ?? Event(PitchingPhase.Start)?.FrameNumber;
            // A fixed, observed pre-stride reference preserves motion within each sequence.
            var reference = frames.Where(f => !f.Rejected && preferred.HasValue && f.Number <= preferred.Value &&
                stamps.ContainsKey(f.Number)).OrderByDescending(f => f.Number)
                .FirstOrDefault(f => Hips(f) is Point p && Shoulders(f) is Point s && (p-s).Length >= .06);
            Point? home = reference == null ? null : Hips(reference);
            Point? noseHome = reference == null ? null : Seen(reference,LandmarkType.Nose);
            if (reference != null && home is Point pelvis && Shoulders(reference) is Point chest)
            {
                result.anchorX=pelvis.X; result.anchorY=pelvis.Y; result.bodyScale=(pelvis-chest).Length;
            }
            foreach (var f in frames)
            {
                if (!stamps.TryGetValue(f.Number,out var stamp)) continue;
                var visual = new CoachingFrame { frame = f.Number, playbackTime = stamp.playbackTime };
                result.frames.Add(visual);
                var sample = new Sample(f.Number,stamp.analysisTime);
                samples.Add(sample);
                if (f.Rejected) continue;
                foreach (var j in independent)
                    if (f.Points.TryGetValue(j,out var point))
                        visual.points.Add(new CoachingPoint { joint=(int)j,x=point.X,y=point.Y,
                            state = f.Manual.Contains(j)?"Manual":f.Interpolated.Contains(j)?"Interpolated":filtered?"Smoothed":"Observed" });
                var pel = Hips(f); var sh = Shoulders(f);
                var ls = Seen(f,LandmarkType.LeftShoulder); var rs = Seen(f,LandmarkType.RightShoulder);
                var lh = Seen(f,LandmarkType.LeftHip); var rh = Seen(f,LandmarkType.RightHip);
                var la = Seen(f,LandmarkType.LeftAnkle); var ra = Seen(f,LandmarkType.RightAnkle);
                var head = Seen(f,LandmarkType.Nose);
                PutLine("shoulderLine",ls,rs); PutLine("pelvisLine",lh,rh);
                if (pel is Point p && sh is Point s)
                    visual.torso = Put("torso", GeometryUtils.Angle(s-p,new Point(0,-1)),p,s);
                if (result.bodyScale is double scale)
                {
                    if (la is Point a && ra is Point b)
                    {
                        Put("stride",(a-b).Length/scale,a,b);
                        if (pel is Point center) Put("balance",(center.X-Point.Midpoint(a,b).X)/scale,a,b,center);
                    }
                    if (head is Point n && noseHome is Point baseNose)
                    {
                        Put("headX",(n.X-baseNose.X)/scale,n,baseNose);
                        Put("headY",(baseNose.Y-n.Y)/scale,n,baseNose);
                    }
                }
                if (hand != ThrowingHand.Unspecified)
                {
                    var arm = Seen(f,shoulder); var e = Seen(f,elbow); var wr = Seen(f,wrist);
                    visual.elbow = Joint("elbow",arm,e,wr);
                    visual.shoulder = Joint("shoulder",e,arm,Seen(f,hip));
                    visual.frontKnee = Joint("frontKnee",Seen(f,frontHip),Seen(f,knee),Seen(f,frontAnkle));
                    if (motion.TryGetValue(f.Number,out var m) && m.KneeHeight.Value is double height && Seen(f,knee) is Point kp)
                        Put("kneeHeight",height,kp);
                    if (result.bodyScale is double torsoScale)
                    {
                        if (arm is Point a && e is Point b)
                        {
                            Put("elbowHeight",(a.Y-b.Y)/torsoScale,a,b);
                            if (Seen(f,gloveShoulder) is Point gs && Seen(f,gloveElbow) is Point ge)
                                Put("elbowAsymmetry",((a.Y-b.Y)-(gs.Y-ge.Y))/torsoScale,a,b,gs,ge);
                        }
                        if (wr is Point point && pel is Point body)
                        {
                            Put("wristX",(point.X-body.X)/torsoScale,point,body);
                            Put("wristY",(body.Y-point.Y)/torsoScale,point,body);
                        }
                    }
                }

                double? Joint(string id, Point? a, Point? b, Point? c) =>
                    a.HasValue && b.HasValue && c.HasValue ? Put(id,GeometryUtils.Angle(a.Value-b.Value,c.Value-b.Value),a.Value,b.Value,c.Value) : null;
                void PutLine(string id,Point? a,Point? b)
                {
                    if (!a.HasValue || !b.HasValue || !result.bodyScale.HasValue ||
                        (a.Value-b.Value).Length < .20*result.bodyScale.Value) return;
                    var d = a.Value-b.Value;
                    Put(id,WrapLine(Math.Atan2(d.Y,d.X)*180/Math.PI),a.Value,b.Value);
                }
                double? Put(string id,double? value,params Point[] points)
                {
                    if (!value.HasValue || !GeometryUtils.Finite(value.Value)) return null;
                    sample.Values[id]=(value.Value,points.Min(q=>q.Confidence));
                    return value;
                }
            }
            return (result,samples);
        }

        private static Point? Seen(Frame f,LandmarkType id) =>
            !f.Manual.Contains(id) && !f.Interpolated.Contains(id) && f.Points.TryGetValue(id,out var p) &&
            p.Confidence >= MinimumEvidence ? p : (Point?)null;
        private static Point? Center(Frame f,LandmarkType a,LandmarkType b) =>
            Seen(f,a) is Point l && Seen(f,b) is Point r ? Point.Midpoint(l,r) : (Point?)null;
        private static Point? Hips(Frame f) => Center(f,LandmarkType.LeftHip,LandmarkType.RightHip);
        private static Point? Shoulders(Frame f) => Center(f,LandmarkType.LeftShoulder,LandmarkType.RightShoulder);
        internal static double WrapLine(double angle) => angle > 90 ? angle-180 : angle < -90 ? angle+180 : angle;
        internal sealed class Sample
        {
            internal Sample(int frame,double time) { Frame=frame; Time=time; }
            internal int Frame { get; }
            internal double Time { get; }
            internal Dictionary<string,(double Value,double Evidence)> Values { get; } = new Dictionary<string,(double,double)>();
        }
    }
}
