using System;
using PitchAnalyzer.Core.Comparison;
using PitchAnalyzer.Core.Models;

namespace PitchAnalyzer.Unity
{
    public sealed class ComparisonController
    {
        private readonly VideoComparisonAnalyzer analyzer = new VideoComparisonAnalyzer();
        private readonly ComparisonTableUI table;

        public ComparisonController(ComparisonTableUI table)
        {
            this.table = table ? table : throw new ArgumentNullException(nameof(table));
        }

        public ComparisonResult CompareAndDisplay(PitchAnalysis a, PitchAnalysis b)
        {
            var result = analyzer.Compare(a, b);
            table.Show(result);
            return result;
        }
    }
}
