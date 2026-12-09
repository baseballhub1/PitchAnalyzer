using System.Collections.Generic;

namespace PitchAnalyzer.Core.Dashboard
{
    public sealed class DisplayValue
    {
        public double? value, confidence;
        public string unit = "", status = "Unavailable", reason = "", basis = "";
        public string limitation = "";
        public bool manual;
    }
    public sealed class DashboardMetric
    {
        public string id = "", label = "", group = "pose";
        public DisplayValue a = new DisplayValue(), b = new DisplayValue(), difference = new DisplayValue();
        public bool summary;
    }
    public sealed class TimelineEvent
    {
        public string phase = "", status = "Unavailable", reason = "";
        public int? frame;
        public double? time, playbackTime, confidence;
        public bool manual;
    }
    public sealed class FrameStamp
    {
        public int frame;
        public double playbackTime, analysisTime;
    }
    public sealed class ChartPoint
    {
        public int frame;
        public double x;
        public double? y, confidence;
        public string state = "Missing", reason = "";
        public bool breakBefore;
    }
    public sealed class ChartSeries
    {
        public string slot = "", label = "";
        public List<ChartPoint> points = new List<ChartPoint>();
    }
    public sealed class DashboardChart
    {
        public string id = "", title = "", group = "joints", kind = "line", xLabel = "", yLabel = "", unit = "", warning = "";
        public List<ChartSeries> series = new List<ChartSeries>();
    }
    public sealed class DashboardSlot
    {
        public string coordinateMode = "raw";
        public string videoFileName = "", hand = "Unspecified", source = "Unspecified", clockBasis = "playback", cameraId = "";
        public double captureScale = 1, timestampOrigin;
        public int width, height;
        public bool hasBall;
        public string ballReleaseMethod = "Unavailable", ballComparisonBasis = "";
        public List<FrameStamp> frames = new List<FrameStamp>();
        public List<TimelineEvent> events = new List<TimelineEvent>();
        public List<DisplayValue> poseValues = new List<DisplayValue>(), ballValues = new List<DisplayValue>();
        public List<string> diagnostics = new List<string>();
        public CaptureQuality? captureQuality;
    }
    public sealed class SyncSample
    {
        public double position;
        public int? frameA, frameB;
        public double? timeA, timeB;
    }
    public sealed class SyncPlan
    {
        public string id = "", label = "", unit = "s", reason = "";
        public bool enabled;
        public double minimum, maximum, rateMultiplierA = 1, rateMultiplierB = 1, positionPerPlaybackSecond = 1;
        public List<SyncSample> samples = new List<SyncSample>();
    }
    public sealed class DashboardDocument
    {
        public int schemaVersion = 1;
        public string analysisId = "", createdUtc = "", title = "Pitch comparison", notice = "";
        public bool filtered, synthetic, shareOnly;
        public DashboardSlot a = new DashboardSlot(), b = new DashboardSlot();
        public List<DashboardMetric> metrics = new List<DashboardMetric>();
        public List<DashboardChart> charts = new List<DashboardChart>();
        public List<SyncPlan> syncModes = new List<SyncPlan>();
        public string cameraWarning = "";
        public List<DashboardMetric>? beforeCorrection;
        public CoachingReport? coaching;
        public string? analysisEngine;
    }
    public sealed class AnalysisRecord
    {
        public int schemaVersion = 1;
        public string analysisId = "", createdUtc = "", pitcherName = "", notes = "";
        public string settingsJson = "", calibrationAJson = "", calibrationBJson = "", manualCorrectionsJson = "";
        public DashboardDocument dashboard = new DashboardDocument();
    }
}
