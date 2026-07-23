using System;
using System.Collections.Generic;

namespace UnityArchitect.Systems.FeatureFlags
{
    public interface IFeatureFlagService
    {
        event Action<FeatureFlagChanged> Changed;

        bool IsEnabled(string key, bool fallback = false);

        void RegisterDefault(string key, bool enabled);

        void SetOverride(string key, bool? enabled);

        void SetRemote(string key, bool? enabled);

        void ApplyRemote(
            IReadOnlyDictionary<string, bool> values,
            bool clearMissing = true);

        void ClearRemote();

        bool TryGet(string key, out FeatureFlagSnapshot snapshot);

        IReadOnlyList<FeatureFlagSnapshot> GetAll();

        void ClearOverrides();
    }

    public readonly struct FeatureFlagSnapshot
    {
        public string Key { get; }
        public bool HasDefaultValue { get; }
        public bool DefaultValue { get; }
        public bool? RemoteValue { get; }
        public bool? OverrideValue { get; }
        public bool IsDefined =>
            HasDefaultValue ||
            RemoteValue.HasValue ||
            OverrideValue.HasValue;
        public bool IsEnabled => OverrideValue ?? RemoteValue ?? DefaultValue;

        public FeatureFlagSnapshot(
            string key,
            bool defaultValue,
            bool? remoteValue,
            bool? overrideValue)
            : this(
                key,
                true,
                defaultValue,
                remoteValue,
                overrideValue)
        {
        }

        public FeatureFlagSnapshot(
            string key,
            bool hasDefaultValue,
            bool defaultValue,
            bool? remoteValue,
            bool? overrideValue)
        {
            Key = key;
            HasDefaultValue = hasDefaultValue;
            DefaultValue = defaultValue;
            RemoteValue = remoteValue;
            OverrideValue = overrideValue;
        }
    }

    public readonly struct FeatureFlagChanged
    {
        public FeatureFlagSnapshot Previous { get; }
        public FeatureFlagSnapshot Current { get; }

        public FeatureFlagChanged(
            FeatureFlagSnapshot previous,
            FeatureFlagSnapshot current)
        {
            Previous = previous;
            Current = current;
        }
    }
}
