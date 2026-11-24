using System;
using System.Threading;
using System.Threading.Tasks;
using PitchAnalyzer.Core.Interfaces;
using PitchAnalyzer.Core.Models;
using Engine = PitchAnalyzer.Core.Analysis.PitchAnalyzer;

namespace PitchAnalyzer.Unity
{
    public sealed class AnalysisController
    {
        private readonly IPitchAnalyzer analyzer;

        public AnalysisController(IPitchAnalyzer analyzer = null)
        {
            this.analyzer = analyzer ?? new Engine();
        }

        public async Task<PitchAnalysis> AnalyzeAsync(IPoseProvider provider, string input, string slot,
            Action<string> report, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(input)) throw new ArgumentException($"{slot} 영상 데이터가 없습니다.");
            cancellationToken.ThrowIfCancellationRequested();
            report?.Invoke($"{slot} 랜드마크 읽는 중");
            PoseVideo video = await provider.LoadAsync(input, cancellationToken);
            if (video == null || video.Frames == null || video.Frames.Count == 0)
                throw new InvalidOperationException($"{slot} 영상에 분석할 프레임이 없습니다.");

            cancellationToken.ThrowIfCancellationRequested();
            report?.Invoke($"{slot} 투구 분석 중");
            var result = await Task.Run(() => analyzer.Analyze(video), cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            return result;
        }
    }
}
