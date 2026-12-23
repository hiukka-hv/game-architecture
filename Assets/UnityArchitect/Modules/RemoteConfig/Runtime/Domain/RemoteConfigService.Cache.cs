using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Systems.Save;

namespace UnityArchitect.Systems.RemoteConfig
{
    internal sealed partial class RemoteConfigService
    {
        private async Task LoadCacheOnceAsync(CancellationToken cancellationToken)
        {
            if (!_isCacheEnabled)
            {
                return;
            }

            if (_cacheLoaded)
            {
                return;
            }

            RemoteConfigSnapshot cachedSnapshot = null;
            string cacheError = null;

            try
            {
                SaveLoadResult<RemoteConfigCacheData> result =
                    await _saveService.TryLoadAsync<
                        RemoteConfigCacheData>(_cacheKey, cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();

                if (result.Success)
                {
                    RemoteConfigSnapshot rawSnapshot =
                        result.Value.ToSnapshot();
                    cachedSnapshot = CreateSchemaSnapshot(
                        rawSnapshot.Values,
                        RemoteConfigOrigin.Cache,
                        rawSnapshot.UpdatedAtUtc,
                        Array.Empty<string>(),
                        out cacheError);
                }
                else if (result.Status == SaveLoadStatus.Corrupted)
                {
                    cacheError =
                        "Remote Config cache is corrupted: " +
                        result.Error;
                }
            }
            catch (OperationCanceledException)
                when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                cacheError =
                    "Remote Config cache could not be loaded: " +
                    exception.Message;
            }

            lock (_stateGate)
            {
                ThrowIfOperationDisposedLocked();
                cancellationToken.ThrowIfCancellationRequested();
                _cachedSnapshot = cachedSnapshot;
                _cacheError = cacheError;
                _cacheLoaded = true;
            }
        }

        [Serializable]
        private sealed class RemoteConfigCacheData
        {
            public string updatedAtUtc;
            public RemoteConfigCacheEntry[] entries =
                Array.Empty<RemoteConfigCacheEntry>();

            public static RemoteConfigCacheData FromSnapshot(RemoteConfigSnapshot snapshot)
            {
                RemoteConfigCacheEntry[] serialized =
                    new RemoteConfigCacheEntry[
                        snapshot.Values.Count];
                int index = 0;

                foreach (KeyValuePair<
                         string,
                         RemoteConfigValue> pair
                         in snapshot.Values)
                {
                    serialized[index++] =
                        RemoteConfigCacheEntry.FromValue(pair.Key, pair.Value);
                }

                Array.Sort(serialized, (left, right) => string.Compare( left.key, right.key, StringComparison.Ordinal));

                return new RemoteConfigCacheData
                {
                    updatedAtUtc =
                        snapshot.UpdatedAtUtc.ToString("O", CultureInfo.InvariantCulture),
                    entries = serialized
                };
            }

            public RemoteConfigSnapshot ToSnapshot()
            {
                if (!DateTimeOffset.TryParse(
                        updatedAtUtc,
                        CultureInfo.InvariantCulture,
                        DateTimeStyles.RoundtripKind,
                        out DateTimeOffset updatedAt))
                {
                    throw new InvalidOperationException("Remote Config cache has an invalid timestamp.");
                }

                RemoteConfigCacheEntry[] source =
                    entries ??
                    Array.Empty<RemoteConfigCacheEntry>();
                Dictionary<string, RemoteConfigValue> values =
                    new Dictionary<string, RemoteConfigValue>(source.Length, StringComparer.Ordinal);

                for (int index = 0; index < source.Length; index++)
                {
                    RemoteConfigCacheEntry entry =
                        source[index]
                        ?? throw new InvalidOperationException(
                            $"Remote Config cache entry {index} is null.");
                    values.Add(entry.key, entry.ToValue());
                }

                return new RemoteConfigSnapshot(values, RemoteConfigOrigin.Cache, updatedAt);
            }
        }

        [Serializable]
        private sealed class RemoteConfigCacheEntry
        {
            public string key;
            public RemoteConfigValueType type;
            public string stringValue;
            public bool booleanValue;
            public long integerValue;
            public double numberValue;

            public static RemoteConfigCacheEntry FromValue(string key, RemoteConfigValue value)
            {
                return new RemoteConfigCacheEntry
                {
                    key = key,
                    type = value.Type,
                    stringValue = value.StringValue,
                    booleanValue = value.BooleanValue,
                    integerValue = value.IntegerValue,
                    numberValue = value.NumberValue
                };
            }

            public RemoteConfigValue ToValue()
            {
                switch (type)
                {
                    case RemoteConfigValueType.String:
                        return RemoteConfigValue.FromString(stringValue);
                    case RemoteConfigValueType.Boolean:
                        return RemoteConfigValue.FromBoolean(booleanValue);
                    case RemoteConfigValueType.Integer:
                        return RemoteConfigValue.FromInteger(integerValue);
                    case RemoteConfigValueType.Number:
                        return RemoteConfigValue.FromNumber(numberValue);
                    case RemoteConfigValueType.Json:
                        return RemoteConfigValue.FromJson(stringValue);
                    default:
                        throw new InvalidOperationException(
                            $"Remote Config cache key '{key}' has " +
                            $"unsupported type '{type}'.");
                }
            }
        }
    }
}
