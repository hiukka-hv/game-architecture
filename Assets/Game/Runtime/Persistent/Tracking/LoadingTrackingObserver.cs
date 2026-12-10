using System;
using System.Collections.Generic;
using UnityArchitect.Systems.Analytics;
using UnityArchitect.Systems.Scene;

namespace Game.Tracking
{
    /// <summary>
    /// Tracks the start-up loading: <c>loading_start</c> when the persistent services come up and
    /// <c>loading_finish</c>, with its duration, when the first playable scene is ready. Shell scenes (persistent,
    /// splash, loading) do not end the loading.
    /// </summary>
    internal sealed class LoadingTrackingObserver : TrackingObserver
    {
        public const string StartEvent = "loading_start";
        public const string FinishEvent = "loading_finish";

        private readonly ISceneService _scenes;
        private readonly IAnalyticsService _analytics;
        private readonly HashSet<string> _shellScenes;
        private readonly Func<DateTime> _now;
        private DateTime _startedAt;
        private bool _finished;

        public LoadingTrackingObserver(ISceneService scenes, IAnalyticsService analytics,
            IEnumerable<string> shellScenes, Func<DateTime> now = null)
        {
            _scenes = scenes ?? throw Missing(nameof(scenes));
            _analytics = analytics ?? throw Missing(nameof(analytics));
            _shellScenes = new HashSet<string>(shellScenes ?? Array.Empty<string>(), StringComparer.OrdinalIgnoreCase);
            _now = now ?? (() => DateTime.UtcNow);
        }

        protected override void Subscribe()
        {
            _startedAt = _now();
            _finished = false;
            _scenes.SceneStateChanged += OnSceneStateChanged;
            _analytics.Track(StartEvent, new Dictionary<string, AnalyticsValue>());
        }

        protected override void Unsubscribe() => _scenes.SceneStateChanged -= OnSceneStateChanged;

        private void OnSceneStateChanged(SceneStateChange change)
        {
            if (_finished || change.Current != SceneState.Initialized || _shellScenes.Contains(change.SceneId))
            {
                return;
            }

            _finished = true;
            _scenes.SceneStateChanged -= OnSceneStateChanged;
            _analytics.Track(FinishEvent, new Dictionary<string, AnalyticsValue>
            {
                ["scene"] = AnalyticsValue.FromString(change.SceneId),
                ["duration_ms"] = AnalyticsValue.FromInteger((long)(_now() - _startedAt).TotalMilliseconds),
            });
        }
    }
}
