using System.Collections.Generic;
using PitchAnalyzer.Core.Models;

namespace PitchAnalyzer.Core.Interfaces
{
    public interface IPitchAnalyzer
    {
        PitchAnalysis Analyze(PoseVideo video, IReadOnlyDictionary<PitchingPhase, int>? manualFrames = null);
    }
}
