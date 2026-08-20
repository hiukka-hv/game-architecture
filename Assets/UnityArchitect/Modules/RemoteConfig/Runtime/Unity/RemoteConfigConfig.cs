using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityArchitect.Systems.RemoteConfig;
using UnityArchitect.Systems.Save;
using UnityArchitect.Systems.Threading;

[assembly: InternalsVisibleTo("UnityArchitect.RemoteConfig.Tests")]

namespace UnityArchitect.Platforms.Unity.RemoteConfig
{
    [CreateAssetMenu(
        fileName = "RemoteConfigConfig",
        menuName = "Unity Architect/Remote Config/Config")]
    public sealed class RemoteConfigConfig : ScriptableObject
    {
        private const string DefaultCacheKey = "remote-config";

        [SerializeField]
        private string cacheKey = DefaultCacheKey;

        [Tooltip(
            "Optional provider. Without one, local defaults and a valid " +
            "persisted cache remain active.")]
        [SerializeField]
        private RemoteConfigSourceAsset source;

        [SerializeField]
        private List<RemoteConfigEntry> entries =
            new List<RemoteConfigEntry>();

        public string CacheKey => string.IsNullOrWhiteSpace(cacheKey)
            ? string.Empty
            : cacheKey.Trim();
        public RemoteConfigSourceAsset Source => source;
        public IReadOnlyList<RemoteConfigEntry> Entries => entries;
        internal bool HasOutputVariables
        {
            get
            {
                for (int index = 0; index < entries.Count; index++)
                {
                    if (entries[index]?.OutputVariable != null)
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        public IReadOnlyDictionary<string, RemoteConfigValue> CreateDefaults()
        {
            ValidateSharedFields();
            var values = new Dictionary<string, RemoteConfigValue>(
                StringComparer.Ordinal);

            for (int index = 0; index < entries.Count; index++)
            {
                RemoteConfigEntry entry = entries[index]
                    ?? throw new InvalidOperationException(
                        $"Remote Config entry {index} is missing.");
                entry.Validate(index);

                if (!values.TryAdd(entry.Key, entry.CreateDefaultValue()))
                {
                    throw new InvalidOperationException(
                        $"Remote Config key '{entry.Key}' is registered " +
                        "more than once.");
                }
            }

            return new ReadOnlyDictionary<string, RemoteConfigValue>(values);
        }

        public void Validate()
        {
            IReadOnlyDictionary<string, RemoteConfigValue> defaults =
                CreateDefaults();
            source?.Validate(defaults);
        }

        internal IRemoteConfigSource CreateSource(
            IReadOnlyDictionary<string, RemoteConfigValue> defaults)
        {
            return source?.CreateSource(defaults);
        }

        internal void ApplyDefaultsToOutputs()
        {
            for (int index = 0; index < entries.Count; index++)
            {
                RemoteConfigEntry entry = entries[index];
                entry?.Apply(entry.CreateDefaultValue());
            }
        }

        internal IRemoteConfigSnapshotApplier CreateSnapshotApplier(
            IMainThreadDispatcher dispatcher)
        {
            return HasOutputVariables
                ? new RemoteConfigVariableApplier(
                    entries.ToArray(),
                    dispatcher)
                : null;
        }

        private void ValidateSharedFields()
        {
            SaveKeyValidator.Validate(CacheKey);
            entries ??= new List<RemoteConfigEntry>();
        }
    }
}
