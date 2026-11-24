using System;
using System.Runtime.InteropServices;
using UnityEngine.Profiling;

namespace PitchAnalyzer.Unity.Pose
{
    public sealed class PosePerformanceMonitor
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
            return ReadWindowsWorkingSet();
#else
            return 0;
#endif
        }
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
        // Mono can return zero from Process.WorkingSet64 on Windows.
        private static long ReadWindowsWorkingSet()
        {
            var counters = new ProcessMemoryCounters { Size = (uint)Marshal.SizeOf<ProcessMemoryCounters>() };
            return GetProcessMemoryInfo(GetCurrentProcess(), ref counters, counters.Size)
                ? (long)counters.WorkingSet.ToUInt64() : 0;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct ProcessMemoryCounters
        {
            public uint Size, PageFaultCount;
            public UIntPtr PeakWorkingSet, WorkingSet;
            public UIntPtr QuotaPeakPagedPool, QuotaPagedPool, QuotaPeakNonPagedPool, QuotaNonPagedPool;
            public UIntPtr PagefileUsage, PeakPagefileUsage;
        }

        [DllImport("kernel32.dll")]
        private static extern IntPtr GetCurrentProcess();

        [DllImport("psapi.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetProcessMemoryInfo(IntPtr process, ref ProcessMemoryCounters counters, uint size);
#endif
    }
}
