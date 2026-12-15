using System;
using System.Collections.Generic;
using System.Linq;
using UnityArchitect.Systems.Analytics;
using UnityArchitect.Systems.UINavigation;

namespace Game.Tracking
{
    /// <summary>
    /// Tracks the game's features, the popup routes <see cref="TrackingConfig"/> lists: <c>feature_open</c> when the
    /// route appears on the popup stack (with the placement the opener set) and <c>feature_close</c> when it leaves,
    /// both with <c>feature_name</c> and <c>open_index</c>; the close adds <c>feature_duration</c> in milliseconds.
    /// Other popups send nothing. <see cref="FeatureTracking"/> keeps the counts across
    /// sessions; without it they start again each session.
    /// </summary>
    internal sealed class FeatureTrackingObserver : TrackingObserver
    {
        public const string OpenEvent = "feature_open";
        public const string CloseEvent = "feature_close";

        private readonly IUIPopupService _popups;
        private readonly IAnalyticsService _analytics;
        private readonly Func<DateTime> _now;
        private readonly FeatureTracking _counts;
        private readonly TrackingConfig _config;
        private readonly Dictionary<string, DateTime> _openedAt = new Dictionary<string, DateTime>();

        public FeatureTrackingObserver(IUIPopupService popups, IAnalyticsService analytics, Func<DateTime> now = null,
            FeatureTracking counts = null, TrackingConfig config = null)
        {
            _config = config;
            _popups = popups ?? throw Missing(nameof(popups));
            _analytics = analytics ?? throw Missing(nameof(analytics));
            _now = now ?? (() => DateTime.UtcNow);
            _counts = counts ?? new FeatureTracking(null, null, null, null);
        }

        protected override void Subscribe()
        {
            _popups.Changed += OnChanged;
            OnChanged();
        }

        protected override void Unsubscribe()
        {
            _popups.Changed -= OnChanged;
            foreach (string route in _openedAt.Keys.ToList())
            {
                Close(route);
            }
        }

        private void OnChanged()
        {
            UINavigationSnapshot snapshot = _popups.GetSnapshot();
            OnRoutesChanged(snapshot.PopupRoutes);
        }

        /// <summary>Opens and closes features to match the popup routes now on screen.</summary>
        internal void OnRoutesChanged(IReadOnlyList<string> popupRoutes)
        {
            var open = new HashSet<string>(popupRoutes.Where(route => FeatureOf(route) != null));
            foreach (string route in _openedAt.Keys.Where(route => !open.Contains(route)).ToList())
            {
                Close(route);
            }

            foreach (string route in open.Where(route => !_openedAt.ContainsKey(route)).ToList())
            {
                string feature = FeatureOf(route);
                _openedAt[route] = _now();
                _analytics.Track(OpenEvent, new Dictionary<string, AnalyticsValue>
                {
                    ["feature_name"] = AnalyticsValue.FromString(feature),
                    ["placement"] = AnalyticsValue.FromString(_counts.TakeOpenPlacement(feature)),
                    ["open_index"] = AnalyticsValue.FromInteger(_counts.NextOpenIndex(feature)),
                });
            }
        }

        private string FeatureOf(string route) => _config != null ? _config.FeatureOf(route) : null;

        private void Close(string route)
        {
            DateTime openedAt = _openedAt[route];
            _openedAt.Remove(route);
            string feature = FeatureOf(route);
            _analytics.Track(CloseEvent, new Dictionary<string, AnalyticsValue>
            {
                ["feature_name"] = AnalyticsValue.FromString(feature),
                ["open_index"] = AnalyticsValue.FromInteger(_counts.OpenIndexOf(feature)),
                ["feature_duration"] = AnalyticsValue.FromInteger((long)(_now() - openedAt).TotalMilliseconds),
            });
        }
    }
}
