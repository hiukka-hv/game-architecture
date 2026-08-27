using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Save;
using UnityArchitect.Systems.RemoteConfig;
using UnityArchitect.Systems.Save;
using UnityArchitect.Systems.Threading;

[assembly: InternalsVisibleTo("UnityArchitect.RemoteConfig.Tests")]

namespace UnityArchitect.Platforms.Unity.RemoteConfig
{
    [CreateAssetMenu(
        fileName = "RemoteConfig",
        menuName = "Unity Architect/Remote Config/Configuration")]
    public sealed class RemoteConfigConfig : ScriptableObject
    {
        private const string DefaultCacheKey = "remote-config";

        [SerializeField]
        private bool isCacheDisabled;

        [SaveKey]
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

        public bool IsCacheEnabled => !isCacheDisabled;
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
                    if (entries[index]?.WritesToVariable == true)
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

            ValidateProviderKeys(values);

            return new ReadOnlyDictionary<string, RemoteConfigValue>(values);
        }

        public void Validate()
        {
            IReadOnlyDictionary<string, RemoteConfigValue> defaults =
                CreateDefaults();
            if (source != null)
            {
                var keyMap = new RemoteConfigProviderKeyMap(
                    entries,
                    defaults,
                    ResolveCurrentPlatform());
                source.Validate(keyMap.ProviderDefaults);
            }
        }

        internal IRemoteConfigSource CreateSource(
            IReadOnlyDictionary<string, RemoteConfigValue> defaults)
        {
            if (source == null)
            {
                return null;
            }

            var keyMap = new RemoteConfigProviderKeyMap(
                entries,
                defaults,
                ResolveCurrentPlatform());
            source.Validate(keyMap.ProviderDefaults);
            return keyMap.Wrap(
                source.CreateSource(keyMap.ProviderDefaults));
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
            if (IsCacheEnabled)
            {
                SaveKeyValidator.Validate(CacheKey);
            }

            entries ??= new List<RemoteConfigEntry>();
        }

        private void ValidateProviderKeys(
            IReadOnlyDictionary<string, RemoteConfigValue> defaults)
        {
            _ = new RemoteConfigProviderKeyMap(
                entries,
                defaults,
                RemoteConfigProviderKeyMap.Platform.Common);
            _ = new RemoteConfigProviderKeyMap(
                entries,
                defaults,
                RemoteConfigProviderKeyMap.Platform.Android);
            _ = new RemoteConfigProviderKeyMap(
                entries,
                defaults,
                RemoteConfigProviderKeyMap.Platform.Ios);
        }

        private static RemoteConfigProviderKeyMap.Platform ResolveCurrentPlatform()
        {
            switch (Application.platform)
            {
                case RuntimePlatform.Android:
                    return RemoteConfigProviderKeyMap.Platform.Android;
                case RuntimePlatform.IPhonePlayer:
                    return RemoteConfigProviderKeyMap.Platform.Ios;
                default:
                    return RemoteConfigProviderKeyMap.Platform.Common;
            }
        }
    }
}
