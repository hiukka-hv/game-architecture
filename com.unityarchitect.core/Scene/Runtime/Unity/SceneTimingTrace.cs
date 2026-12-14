using System;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Diagnostics;
using System.Text;
using UnityEngine;
#endif

namespace UnityArchitect.Platforms.Unity.Scene
{
    /// <summary>
    /// Development-only trace that logs how long each stage of a scene operation took. In release builds
    /// every call is empty and <see cref="Start"/> returns one shared instance, so nothing is allocated.
    /// </summary>
    internal sealed class SceneTimingTrace : IDisposable
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private readonly string _label;
        private readonly Stopwatch _stopwatch = Stopwatch.StartNew();
        private readonly StringBuilder _stages = new StringBuilder();
        private string _stage;
        private long _stageStartMs;
        private bool _completed;

        private SceneTimingTrace(string label, string firstStage)
        {
            _label = label;
            _stage = firstStage;
        }
#else
        private static readonly SceneTimingTrace Disabled = new SceneTimingTrace();
#endif

        /// <summary>Starts a trace; <paramref name="label"/> identifies the scene and action in the log.</summary>
        public static SceneTimingTrace Start(string label, string firstStage)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            return new SceneTimingTrace(label, firstStage);
#else
            return Disabled;
#endif
        }

        /// <summary>Closes the current stage and begins the next one.</summary>
        public void Stage(string stage)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            long now = _stopwatch.ElapsedMilliseconds;
            _stages.Append(_stage).Append('=').Append(now - _stageStartMs).Append("ms ");
            _stage = stage;
            _stageStartMs = now;
#endif
        }

        /// <summary>Marks the traced operation as finished successfully.</summary>
        public void Complete()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            _completed = true;
#endif
        }

        /// <summary>Writes the trace to the Unity console.</summary>
        public void Dispose()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            UnityEngine.Debug.Log(
                $"[SceneTiming] {_label} completed={_completed} lastStage={_stage} " +
                $"stages=[{_stages}] totalMs={_stopwatch.ElapsedMilliseconds}");
#endif
        }
    }
}
