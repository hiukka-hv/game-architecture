namespace UnityArchitect.GameFlow
{
    public sealed class GameFlowPerformanceSnapshot
    {
        public long SampledFrameCount { get; }
        public long MainThreadSampleCount { get; }
        public double MaximumMainThreadMilliseconds { get; }
        public long FramesOverTargetBudget { get; }
        public long FramesOverHitchBudget { get; }
        public long GcSampleCount { get; }
        public long TotalGcAllocatedBytes { get; }
        public long MaximumGcAllocatedBytes { get; }
        public double TargetFrameMilliseconds { get; }

        public bool HasMainThreadSamples =>
            MainThreadSampleCount > 0;

        public bool HasGcSamples =>
            GcSampleCount > 0;

        internal GameFlowPerformanceSnapshot(
            long sampledFrameCount,
            long mainThreadSampleCount,
            double maximumMainThreadMilliseconds,
            long framesOverTargetBudget,
            long framesOverHitchBudget,
            long gcSampleCount,
            long totalGcAllocatedBytes,
            long maximumGcAllocatedBytes,
            double targetFrameMilliseconds)
        {
            SampledFrameCount = sampledFrameCount;
            MainThreadSampleCount = mainThreadSampleCount;
            MaximumMainThreadMilliseconds =
                maximumMainThreadMilliseconds;
            FramesOverTargetBudget = framesOverTargetBudget;
            FramesOverHitchBudget = framesOverHitchBudget;
            GcSampleCount = gcSampleCount;
            TotalGcAllocatedBytes = totalGcAllocatedBytes;
            MaximumGcAllocatedBytes = maximumGcAllocatedBytes;
            TargetFrameMilliseconds = targetFrameMilliseconds;
        }
    }
}
