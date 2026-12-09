using System;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;

namespace PitchAnalyzer.Core.BallTracking
{
    public static class BallTrackJson
    {
        public static BallTrackDocument Read(string json)
        {
            try
            {
                using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(json)))
                {
                    var document = (BallTrackDocument?)new DataContractJsonSerializer(typeof(BallTrackDocument)).ReadObject(stream);
                    if (document == null) throw new InvalidDataException("Empty ball tracking document.");
                    Validate(document);
                    return document;
                }
            }
            catch (SerializationException ex) { throw new InvalidDataException("Invalid ball tracking JSON.", ex); }
        }

        public static void Validate(BallTrackDocument d)
        {
            if (d.schemaVersion != 1 || d.width <= 0 || d.height <= 0 || d.coordinateSpace != "original-decoded-pixels" ||
                d.frames == null || !Finite(d.captureSecondsPerPlaybackSecond) || d.captureSecondsPerPlaybackSecond <= 0 ||
                !Finite(d.timestampOriginSeconds)) throw new InvalidDataException("Unsupported schema, dimensions, coordinates or capture scale.");
            int number = -1; double time = -1;
            foreach (var f in d.frames)
            {
                if (f == null || f.frameNumber <= number || !Finite(f.timestampSeconds) || !Finite(f.timestampSeconds*d.captureSecondsPerPlaybackSecond) ||
                    f.timestampSeconds < 0 || f.timestampSeconds <= time ||
                    !Finite(f.confidence) || f.confidence < 0 || f.confidence > 1 ||
                    !new[] { "Detected", "Interpolated", "Missing", "Manual" }.Contains(f.observation))
                    throw new InvalidDataException("Ball frames require unique ordered frame numbers, increasing PTS and valid confidence/state.");
                if (f.observation == "Missing" ? f.x.HasValue || f.y.HasValue :
                    !f.x.HasValue || !f.y.HasValue || !Finite(f.x.Value) || !Finite(f.y.Value) ||
                    f.x < 0 || f.x >= d.width || f.y < 0 || f.y >= d.height)
                    throw new InvalidDataException("Missing samples must have null coordinates; tracked coordinates must be inside the decoded image.");
                number = f.frameNumber; time = f.timestampSeconds;
            }
        }
        internal static bool Finite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);
    }
}
