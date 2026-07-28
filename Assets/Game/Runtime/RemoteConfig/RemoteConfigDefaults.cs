using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using UnityEngine;
using UnityArchitect.Systems.RemoteConfig;
using UnityArchitect.Systems.Save;

namespace Game.RemoteConfig
{
    [CreateAssetMenu(
        fileName = "RemoteConfigDefaults",
        menuName = "Game/Remote Config/Defaults")]
    public sealed class RemoteConfigDefaults :
        ScriptableObject
    {
        private const string DefaultCacheKey = "remote-config";
        private const string DefaultFeatureFlagPrefix =
            "feature_flags.";

        [SerializeField]
        private string cacheKey = DefaultCacheKey;

        [SerializeField]
        private string featureFlagPrefix =
            DefaultFeatureFlagPrefix;

        [SerializeField]
        private Entry[] entries = Array.Empty<Entry>();

        public string CacheKey => cacheKey;
        public string FeatureFlagPrefix => featureFlagPrefix;

        public IReadOnlyDictionary<string, RemoteConfigValue>
            CreateValues()
        {
            ValidateSharedFields();

            Dictionary<string, RemoteConfigValue> values =
                new Dictionary<string, RemoteConfigValue>(
                    StringComparer.Ordinal);
            Entry[] source = entries ?? Array.Empty<Entry>();

            for (int index = 0; index < source.Length; index++)
            {
                Entry entry = source[index];
                if (entry == null)
                {
                    throw new InvalidOperationException(
                        $"Remote Config default entry {index} is null.");
                }

                if (string.IsNullOrWhiteSpace(entry.key))
                {
                    throw new InvalidOperationException(
                        $"Remote Config default entry {index} has an " +
                        "empty key.");
                }

                string key = entry.key.Trim();
                if (values.ContainsKey(key))
                {
                    throw new InvalidOperationException(
                        $"Remote Config default key '{key}' is " +
                        "registered more than once.");
                }

                values.Add(
                    key,
                    entry.CreateValue(index));
            }

            return new ReadOnlyDictionary<
                string,
                RemoteConfigValue>(values);
        }

        public void Validate()
        {
            CreateValues();
        }

        private void ValidateSharedFields()
        {
            SaveKeyValidator.Validate(cacheKey);

            if (string.IsNullOrWhiteSpace(featureFlagPrefix))
            {
                throw new InvalidOperationException(
                    "Remote Config feature flag prefix is not configured.");
            }

            if (featureFlagPrefix != featureFlagPrefix.Trim())
            {
                throw new InvalidOperationException(
                    "Remote Config feature flag prefix cannot contain " +
                    "leading or trailing whitespace.");
            }
        }

        [Serializable]
        private sealed class Entry
        {
            public string key = string.Empty;
            public RemoteConfigValueType type =
                RemoteConfigValueType.String;
            public string stringValue = string.Empty;
            public bool booleanValue = false;
            public long integerValue = 0L;
            public double numberValue = 0d;

            [TextArea]
            public string description = string.Empty;

            public RemoteConfigValue CreateValue(int index)
            {
                switch (type)
                {
                    case RemoteConfigValueType.String:
                        return RemoteConfigValue.FromString(
                            stringValue);
                    case RemoteConfigValueType.Boolean:
                        return RemoteConfigValue.FromBoolean(
                            booleanValue);
                    case RemoteConfigValueType.Integer:
                        return RemoteConfigValue.FromInteger(
                            integerValue);
                    case RemoteConfigValueType.Number:
                        try
                        {
                            return RemoteConfigValue.FromNumber(
                                numberValue);
                        }
                        catch (ArgumentOutOfRangeException exception)
                        {
                            throw new InvalidOperationException(
                                $"Remote Config default entry {index} " +
                                "has an invalid number.",
                                exception);
                        }
                    default:
                        throw new InvalidOperationException(
                            $"Remote Config default entry {index} has " +
                            $"unsupported type '{type}'.");
                }
            }
        }
    }
}
