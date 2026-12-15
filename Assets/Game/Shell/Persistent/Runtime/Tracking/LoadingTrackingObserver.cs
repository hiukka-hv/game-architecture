using System;
using System.Collections.Generic;
using UnityArchitect.Systems.Analytics;
using UnityArchitect.Systems.Scene;

namespace Game.Tracking
{
    /// <summary>
    /// Tracks the start-up loading: <c>loading_start</c> when the persistent services come up and
    /// <c>loading_finish</c>, with <c>load_time</c> in milliseconds, when the first playable scene is ready. Both
    /// carry the <c>placement</c> of <see cref="TrackingConfig.StartupLoadingPlacement"/>. Shell scenes (persistent,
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
        private readonly string _placement;
        private DateTime _startedAt;
        private bool _finished;

        public LoadingTrackingObserver(ISceneService scenes, IAnalyticsService analytics,
            IEnumerable<string> shellScenes, string placement, Func<DateTime> now = null)
        {
            _placement = placement ?? string.Empty;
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
            _analytics.Track(StartEvent, new Dictionary<string, AnalyticsValue>
            {
                ["placement"] = AnalyticsValue.FromString(_placement),
            });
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
                ["placement"] = AnalyticsValue.FromString(_placement),
                ["load_time"] = AnalyticsValue.FromInteger((long)(_now() - _startedAt).TotalMilliseconds),
            });
        }
    }
}
