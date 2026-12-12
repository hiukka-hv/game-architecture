using System;
using System.Collections.Generic;
using Game.Persistent;
using UnityArchitect.Systems.Analytics;

namespace Game.Tracking
{
    /// <summary>Sends the user properties of every <see cref="ITrackingUserPropertySource"/> when they change.</summary>
    internal sealed class UserPropertyTrackingObserver : TrackingObserver
    {
        private readonly IAnalyticsService _analytics;
        private readonly IReadOnlyList<ITrackingUserPropertySource> _sources;
        private readonly GamePlayerProgressService _progress;
        private readonly Dictionary<string, AnalyticsValue> _sent = new Dictionary<string, AnalyticsValue>();

        /// <param name="progress">Null when the game saves no progress: properties are sent once at start.</param>
        public UserPropertyTrackingObserver(IAnalyticsService analytics,
            IReadOnlyList<ITrackingUserPropertySource> sources, GamePlayerProgressService progress)
        {
            _analytics = analytics ?? throw Missing(nameof(analytics));
            _sources = sources ?? Array.Empty<ITrackingUserPropertySource>();
            _progress = progress;
        }

        protected override void Subscribe()
        {
            if (_progress != null)
            {
                _progress.Changed += Refresh;
            }

            Refresh();
        }

        protected override void Unsubscribe()
        {
            if (_progress != null)
            {
                _progress.Changed -= Refresh;
            }
        }

        /// <summary>Collects every source and sends the properties whose value changed.</summary>
        public void Refresh()
        {
            var properties = new Dictionary<string, AnalyticsValue>();
            foreach (ITrackingUserPropertySource source in _sources)
            {
                source.Collect(properties);
            }

            foreach (KeyValuePair<string, AnalyticsValue> property in properties)
            {
                if (_sent.TryGetValue(property.Key, out AnalyticsValue sent) && sent.Equals(property.Value))
                {
                    continue;
                }

                _sent[property.Key] = property.Value;
                _analytics.SetUserProperty(property.Key, property.Value);
            }
        }
    }
}
