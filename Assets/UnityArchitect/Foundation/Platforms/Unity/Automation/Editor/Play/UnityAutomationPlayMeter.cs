using System;
using System.Collections.Generic;
using Unity.Profiling;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Automation.Editor
{
    internal sealed class UnityAutomationPlayMeter : IDisposable
    {
        private const float BytesPerKb = 1024f;
        private const float BytesPerMb = 1024f * 1024f;
        private const float NanosecondsPerMs = 1000000f;

        private readonly ProfilerRecorder _mainThread = Start(ProfilerCategory.Internal, "Main Thread");
        private readonly ProfilerRecorder _gcAllocated = Start(ProfilerCategory.Memory, "GC Allocated In Frame");
        private readonly ProfilerRecorder _drawCalls = Start(ProfilerCategory.Render, "Draw Calls Count");
        private readonly ProfilerRecorder _batches = Start(ProfilerCategory.Render, "Batches Count");
        private readonly ProfilerRecorder _setPassCalls = Start(ProfilerCategory.Render, "SetPass Calls Count");
        private readonly ProfilerRecorder _usedMemory = Start(ProfilerCategory.Memory, "Total Used Memory");
        private readonly List<float> _frameMs = new List<float>();
        private readonly List<float> _mainThreadMs = new List<float>();
        private readonly List<float> _gcKb = new List<float>();
        private readonly List<float> _drawCallCounts = new List<float>();
        private readonly List<float> _batchCounts = new List<float>();
        private readonly List<float> _setPassCounts = new List<float>();

        public void Sample()
        {
            _frameMs.Add(Time.unscaledDeltaTime * 1000f);
            Add(_mainThreadMs, _mainThread, NanosecondsPerMs);
            Add(_gcKb, _gcAllocated, BytesPerKb);
            Add(_drawCallCounts, _drawCalls, 1f);
            Add(_batchCounts, _batches, 1f);
            Add(_setPassCounts, _setPassCalls, 1f);
        }

        public UnityAutomationPlayMeasurement Finish(string name) => new UnityAutomationPlayMeasurement
        {
            name = name,
            frames = _frameMs.Count,
            frameMsAverage = UnityAutomationPlayMeasurement.Average(_frameMs),
            frameMsP95 = UnityAutomationPlayMeasurement.Percentile(_frameMs, 95f),
            frameMsMax = UnityAutomationPlayMeasurement.Max(_frameMs),
            mainThreadMsAverage = UnityAutomationPlayMeasurement.Average(_mainThreadMs),
            gcKbPerFrameAverage = UnityAutomationPlayMeasurement.Average(_gcKb),
            gcKbPerFrameMax = UnityAutomationPlayMeasurement.Max(_gcKb),
            drawCallsAverage = UnityAutomationPlayMeasurement.Average(_drawCallCounts),
            batchesAverage = UnityAutomationPlayMeasurement.Average(_batchCounts),
            setPassCallsAverage = UnityAutomationPlayMeasurement.Average(_setPassCounts),
            usedMemoryMb = HasValue(_usedMemory) ? _usedMemory.LastValue / BytesPerMb : -1f
        };

        public void Dispose()
        {
            _mainThread.Dispose();
            _gcAllocated.Dispose();
            _drawCalls.Dispose();
            _batches.Dispose();
            _setPassCalls.Dispose();
            _usedMemory.Dispose();
        }

        private static void Add(List<float> values, ProfilerRecorder recorder, float divisor)
        {
            if (HasValue(recorder))
            {
                values.Add(recorder.LastValue / divisor);
            }
        }

        private static bool HasValue(ProfilerRecorder recorder) => recorder.Valid && recorder.Count > 0;

        private static ProfilerRecorder Start(ProfilerCategory category, string counter)
        {
            try
            {
                return ProfilerRecorder.StartNew(category, counter, 1);
            }
            catch (ArgumentException)
            {
                // A counter this Unity version or platform lacks is reported as -1.
                return default;
            }
        }
    }
}
