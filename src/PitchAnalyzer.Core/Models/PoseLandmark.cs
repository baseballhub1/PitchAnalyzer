namespace PitchAnalyzer.Core.Models
{
    public sealed class PoseLandmark
    {
        public LandmarkType Type { get; set; }
        public int Number => (int)Type;
        public string Name => Type.ToString();
        public double X { get; set; }
        public double Y { get; set; }
        public double Z { get; set; }
        public double Visibility { get; set; }
        public double? Presence { get; set; }
    }
}
