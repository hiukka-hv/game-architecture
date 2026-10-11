using System;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor
{
    internal static class AudioSizeEstimator
    {
        public static long EstimateDecodedBytes(
            float lengthSeconds,
            int channels,
            int frequency)
        {
            return (long)Math.Ceiling(
                Math.Max(0f, lengthSeconds) *
                Math.Max(1, channels) *
                Math.Max(1, frequency) *
                sizeof(short));
        }

    }
}
