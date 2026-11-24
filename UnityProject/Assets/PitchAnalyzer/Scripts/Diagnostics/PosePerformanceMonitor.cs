using UnityEngine.Profiling;

namespace PitchAnalyzer.Unity.Pose
{
    internal sealed class PosePerformanceMonitor
    {
        private double totalMs;
        private long initialMemory;
        private long initialWorkingSet;
        public int Frames { get; private set; }
        public double InitializerMs { get; private set; }
        public double MeanMs => Frames == 0 ? 0 : totalMs / Frames;
        public double InferenceFps => MeanMs > 0 ? 1000 / MeanMs : 0;
        public long UnityMemory { get; private set; }
        public long UnityMemoryDelta => UnityMemory - initialMemory;
        public long WorkingSet { get; private set; }
        public long WorkingSetDelta => WorkingSet - initialWorkingSet;

        public void Reset()
        {
            totalMs = InitializerMs = 0;
            Frames = 0;
            initialMemory = UnityMemory = Profiler.GetTotalAllocatedMemoryLong();
            initialWorkingSet = WorkingSet = ReadWorkingSet();
        }

        public void Record(double initializer, double inference)
        {
            Frames++;
            InitializerMs = initializer;
            totalMs += inference;
            UnityMemory = Profiler.GetTotalAllocatedMemoryLong();
        }

        public void Finish() { WorkingSet = ReadWorkingSet(); }

        private static long ReadWorkingSet()
        {
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
            using var process = System.Diagnostics.Process.GetCurrentProcess();
            return process.WorkingSet64;
#else
            return 0;
#endif
        }
    }
}
