using System;
using System.Collections.Generic;
using UnityArchitect.Systems.FeatureFlags;
using UnityArchitect.Systems.RemoteConfig;

namespace Game.RemoteConfig
{
    internal sealed class RemoteConfigFeatureFlagSynchronizer
    {
        private readonly IFeatureFlagService _featureFlags;
        private readonly string _prefix;

        public RemoteConfigFeatureFlagSynchronizer(
            IFeatureFlagService featureFlags,
            string prefix)
        {
            _featureFlags = featureFlags
                ?? throw new ArgumentNullException(
                    nameof(featureFlags));

            if (string.IsNullOrWhiteSpace(prefix))
            {
                throw new ArgumentException(
                    "Feature flag prefix cannot be empty.",
                    nameof(prefix));
            }

            _prefix = prefix;
        }

        public void Apply(RemoteConfigSnapshot snapshot)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            Dictionary<string, bool> values =
                new Dictionary<string, bool>(
                    StringComparer.Ordinal);

            foreach (KeyValuePair<
                     string,
                     RemoteConfigValue> pair
                     in snapshot.Values)
            {
                if (!pair.Key.StartsWith(
                        _prefix,
                        StringComparison.Ordinal))
                {
                    continue;
                }

                string featureKey =
                    pair.Key.Substring(_prefix.Length);

                if (string.IsNullOrWhiteSpace(featureKey))
                {
                    throw new InvalidOperationException(
                        $"Remote Config key '{pair.Key}' does not contain " +
                        "a feature flag name after the configured prefix.");
                }

                if (!pair.Value.TryGetBoolean(out bool enabled))
                {
                    throw new InvalidOperationException(
                        $"Remote Config feature flag '{pair.Key}' must " +
                        "contain a Boolean value.");
                }

                if (values.ContainsKey(featureKey))
                {
                    throw new InvalidOperationException(
                        $"Remote Config feature flag '{featureKey}' is " +
                        "registered more than once.");
                }

                values.Add(featureKey, enabled);
            }

            _featureFlags.ApplyRemote(
                values,
                true);
        }
    }
}
