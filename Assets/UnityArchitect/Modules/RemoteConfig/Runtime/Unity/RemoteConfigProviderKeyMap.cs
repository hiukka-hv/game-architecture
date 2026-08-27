using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Systems.RemoteConfig;

namespace UnityArchitect.Platforms.Unity.RemoteConfig
{
    internal sealed class RemoteConfigProviderKeyMap
    {
        internal enum Platform
        {
            Common = 0,
            Android = 1,
            Ios = 2
        }

        private readonly IReadOnlyDictionary<string, string>
            _providerToLogical;
        private readonly bool _isIdentity;

        public IReadOnlyDictionary<string, RemoteConfigValue>
            ProviderDefaults { get; }

        public RemoteConfigProviderKeyMap(
            IReadOnlyList<RemoteConfigEntry> entries,
            IReadOnlyDictionary<string, RemoteConfigValue> logicalDefaults,
            Platform platform)
        {
            if (entries == null)
            {
                throw new ArgumentNullException(nameof(entries));
            }
            if (logicalDefaults == null)
            {
                throw new ArgumentNullException(nameof(logicalDefaults));
            }
            if (!Enum.IsDefined(
                    typeof(Platform),
                    platform))
            {
                throw new ArgumentOutOfRangeException(nameof(platform));
            }

            var providerDefaults =
                new Dictionary<string, RemoteConfigValue>(
                    entries.Count,
                    StringComparer.Ordinal);
            var providerToLogical = new Dictionary<string, string>(
                entries.Count,
                StringComparer.Ordinal);
            bool isIdentity = true;

            for (int index = 0; index < entries.Count; index++)
            {
                RemoteConfigEntry entry = entries[index]
                    ?? throw new InvalidOperationException(
                        $"Remote Config entry {index} is missing.");
                string logicalKey = entry.Key;
                if (!logicalDefaults.TryGetValue(
                        logicalKey,
                        out RemoteConfigValue value))
                {
                    throw new InvalidOperationException(
                        $"Remote Config logical key '{logicalKey}' has no " +
                        "declared default.");
                }

                string providerKey = entry.GetProviderKey(platform);
                if (!providerDefaults.TryAdd(providerKey, value))
                {
                    throw new InvalidOperationException(
                        $"Remote Config provider key '{providerKey}' is " +
                        $"registered more than once for {platform}.");
                }

                providerToLogical.Add(providerKey, logicalKey);
                isIdentity &= string.Equals(
                    providerKey,
                    logicalKey,
                    StringComparison.Ordinal);
            }

            ProviderDefaults = new ReadOnlyDictionary<
                string,
                RemoteConfigValue>(providerDefaults);
            _providerToLogical = new ReadOnlyDictionary<string, string>(
                providerToLogical);
            _isIdentity = isIdentity;
        }

        public IRemoteConfigSource Wrap(IRemoteConfigSource source)
        {
            if (source == null || _isIdentity)
            {
                return source;
            }

            return new MappedRemoteConfigSource(
                source,
                _providerToLogical);
        }

        private sealed class MappedRemoteConfigSource :
            IRemoteConfigSource
        {
            private readonly IRemoteConfigSource _source;
            private readonly IReadOnlyDictionary<string, string>
                _providerToLogical;

            public MappedRemoteConfigSource(
                IRemoteConfigSource source,
                IReadOnlyDictionary<string, string> providerToLogical)
            {
                _source = source ??
                    throw new ArgumentNullException(nameof(source));
                _providerToLogical = providerToLogical ??
                    throw new ArgumentNullException(
                        nameof(providerToLogical));
            }

            public async Task<RemoteConfigPayload> FetchAsync(
                CancellationToken cancellationToken = default)
            {
                RemoteConfigPayload payload = await _source
                    .FetchAsync(cancellationToken)
                    .ConfigureAwait(false);
                if (payload == null)
                {
                    return null;
                }

                var values = new Dictionary<string, RemoteConfigValue>(
                    payload.Values.Count,
                    StringComparer.Ordinal);
                foreach (KeyValuePair<string, RemoteConfigValue> pair
                         in payload.Values)
                {
                    string logicalKey =
                        _providerToLogical.TryGetValue(
                            pair.Key,
                            out string mapped)
                            ? mapped
                            : pair.Key;
                    if (!values.TryAdd(logicalKey, pair.Value))
                    {
                        throw new InvalidOperationException(
                            $"Remote Config provider payload maps more " +
                            $"than one value to logical key " +
                            $"'{logicalKey}'.");
                    }
                }

                return new RemoteConfigPayload(
                    values,
                    payload.FetchedAtUtc);
            }
        }
    }
}
