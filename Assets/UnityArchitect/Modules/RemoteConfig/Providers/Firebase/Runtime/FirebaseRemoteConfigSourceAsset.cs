using System;
using System.Collections.Generic;
using UnityEngine;
using UnityArchitect.Systems.RemoteConfig;

namespace UnityArchitect.Platforms.Unity.RemoteConfig.Firebase
{
    public enum FirebaseRemoteConfigFetchPolicy
    {
        Production = 0,
        Development = 1,
        Custom = 2
    }

    [CreateAssetMenu(
        fileName = "FirebaseRemoteConfigSource",
        menuName = "Unity Architect/Remote Config/Providers/Firebase")]
    public sealed class FirebaseRemoteConfigSourceAsset :
        RemoteConfigSourceAsset
    {
        private const double ProductionIntervalHours = 12d;

        [SerializeField]
        [Tooltip(
            "Production uses Firebase's 12-hour minimum interval. " +
            "Development fetches whenever startup refresh runs. Custom " +
            "uses the interval below.")]
        private FirebaseRemoteConfigFetchPolicy fetchPolicy =
            FirebaseRemoteConfigFetchPolicy.Production;

        [SerializeField]
        [Min(0f)]
        [Tooltip(
            "Minimum hours between backend fetches when policy is Custom.")]
        private float customMinimumFetchIntervalHours = 1f;

        [SerializeField]
        [Min(1f)]
        [Tooltip(
            "Firebase fetch timeout in seconds. Valid range: 1 to 60.")]
        private float fetchTimeoutSeconds = 4f;

        public override string DisplayName => "Firebase Remote Config";
        public FirebaseRemoteConfigFetchPolicy FetchPolicy => fetchPolicy;
        public float FetchTimeoutSeconds => fetchTimeoutSeconds;

        public TimeSpan MinimumFetchInterval
        {
            get
            {
                switch (fetchPolicy)
                {
                    case FirebaseRemoteConfigFetchPolicy.Production:
                        return TimeSpan.FromHours(
                            ProductionIntervalHours);
                    case FirebaseRemoteConfigFetchPolicy.Development:
                        return TimeSpan.Zero;
                    case FirebaseRemoteConfigFetchPolicy.Custom:
                        return TimeSpan.FromHours(
                            customMinimumFetchIntervalHours);
                    default:
                        throw new InvalidOperationException(
                            $"Unsupported Firebase Remote Config fetch " +
                            $"policy '{fetchPolicy}'.");
                }
            }
        }

        public override void Validate(
            IReadOnlyDictionary<string, RemoteConfigValue> defaults)
        {
            base.Validate(defaults);

            if (!Enum.IsDefined(
                    typeof(FirebaseRemoteConfigFetchPolicy),
                    fetchPolicy))
            {
                throw new InvalidOperationException(
                    $"Unsupported Firebase Remote Config fetch policy " +
                    $"'{fetchPolicy}'.");
            }

            if (float.IsNaN(fetchTimeoutSeconds) ||
                float.IsInfinity(fetchTimeoutSeconds) ||
                fetchTimeoutSeconds < 1f ||
                fetchTimeoutSeconds > 60f)
            {
                throw new InvalidOperationException(
                    "Firebase Remote Config fetch timeout must be between " +
                    "1 and 60 seconds.");
            }

            if (fetchPolicy == FirebaseRemoteConfigFetchPolicy.Custom &&
                (float.IsNaN(customMinimumFetchIntervalHours) ||
                 float.IsInfinity(customMinimumFetchIntervalHours) ||
                 customMinimumFetchIntervalHours < 0f ||
                 customMinimumFetchIntervalHours > 168f))
            {
                throw new InvalidOperationException(
                    "Firebase Remote Config custom minimum fetch interval " +
                    "must be between 0 and 168 hours.");
            }
        }

        public override IRemoteConfigSource CreateSource(
            IReadOnlyDictionary<string, RemoteConfigValue> defaults)
        {
            Validate(defaults);

            return new FirebaseRemoteConfigSource(
                defaults,
                MinimumFetchInterval,
                TimeSpan.FromSeconds(fetchTimeoutSeconds));
        }
    }
}
