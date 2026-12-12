using System;
using System.Collections.Generic;
using System.Linq;
using UnityArchitect.Systems.Analytics;
using UnityArchitect.Systems.UINavigation;

namespace Game.Tracking
{
    /// <summary>
    /// Tracks popups as features: <c>feature_open</c> when a route appears on the popup stack, with the screen it
    /// opened over as <c>placement</c>, and <c>feature_close</c> with how long it stayed open.
    /// </summary>
    internal sealed class FeatureTrackingObserver : TrackingObserver
    {
        public const string OpenEvent = "feature_open";
        public const string CloseEvent = "feature_close";

        private readonly IUIPopupService _popups;
        private readonly IAnalyticsService _analytics;
        private readonly Func<DateTime> _now;
        private readonly Dictionary<string, DateTime> _openedAt = new Dictionary<string, DateTime>();

        public FeatureTrackingObserver(IUIPopupService popups, IAnalyticsService analytics, Func<DateTime> now = null)
        {
            _popups = popups ?? throw Missing(nameof(popups));
            _analytics = analytics ?? throw Missing(nameof(analytics));
            _now = now ?? (() => DateTime.UtcNow);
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
            OnRoutesChanged(snapshot.ScreenRoutes, snapshot.PopupRoutes);
        }

        /// <summary>Opens and closes features to match the routes now on screen.</summary>
        internal void OnRoutesChanged(IReadOnlyList<string> screenRoutes, IReadOnlyList<string> popupRoutes)
        {
            var open = new HashSet<string>(popupRoutes);
            foreach (string route in _openedAt.Keys.Where(route => !open.Contains(route)).ToList())
            {
                Close(route);
            }

            string placement = screenRoutes.Count > 0 ? screenRoutes[screenRoutes.Count - 1] : string.Empty;
            foreach (string route in popupRoutes.Where(route => !_openedAt.ContainsKey(route)))
            {
                _openedAt[route] = _now();
                _analytics.Track(OpenEvent, new Dictionary<string, AnalyticsValue>
                {
                    ["feature"] = AnalyticsValue.FromString(route),
                    ["placement"] = AnalyticsValue.FromString(placement),
                });
            }
        }

        private void Close(string route)
        {
            DateTime openedAt = _openedAt[route];
            _openedAt.Remove(route);
            _analytics.Track(CloseEvent, new Dictionary<string, AnalyticsValue>
            {
                ["feature"] = AnalyticsValue.FromString(route),
                ["duration_ms"] = AnalyticsValue.FromInteger((long)(_now() - openedAt).TotalMilliseconds),
            });
        }
    }
}
