using System;
using System.Collections.Generic;
using System.Linq;

namespace UnityArchitect.Platforms.Unity.Automation.Editor
{
    [Serializable]
    internal sealed class UnityAutomationPlayMeasurement
    {
        public string name;
        public int frames;
        public float frameMsAverage;
        public float frameMsP95;
        public float frameMsMax;
        public float mainThreadMsAverage;
        public float gcKbPerFrameAverage;
        public float gcKbPerFrameMax;
        public float drawCallsAverage;
        public float batchesAverage;
        public float setPassCallsAverage;
        public float usedMemoryMb;

        public static float Average(IReadOnlyList<float> values) => values.Count == 0 ? -1f : values.Average();

        public static float Max(IReadOnlyList<float> values) => values.Count == 0 ? -1f : values.Max();

        public static float Percentile(IReadOnlyList<float> values, float percent)
        {
            if (values.Count == 0)
            {
                return -1f;
            }

            float[] sorted = values.OrderBy(value => value).ToArray();
            int index = (int)Math.Ceiling(percent / 100f * sorted.Length) - 1;
            return sorted[Math.Max(0, Math.Min(index, sorted.Length - 1))];
        }
    }
}
