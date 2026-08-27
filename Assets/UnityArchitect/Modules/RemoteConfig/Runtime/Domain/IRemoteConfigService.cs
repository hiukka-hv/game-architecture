using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.RemoteConfig
{
    public enum RemoteConfigOrigin
    {
        Defaults = 0,
        Cache = 1,
        Remote = 2
    }

    public sealed class RemoteConfigSnapshot
    {
        public IReadOnlyDictionary<string, RemoteConfigValue> Values
        {
            get;
        }

        public RemoteConfigOrigin Origin { get; }
        public System.DateTimeOffset UpdatedAtUtc { get; }

        internal RemoteConfigSnapshot(
            IReadOnlyDictionary<string, RemoteConfigValue> values,
            RemoteConfigOrigin origin,
            System.DateTimeOffset updatedAtUtc)
        {
            Values = RemoteConfigValues.Normalize(
                values,
                nameof(values));
            Origin = origin;
            UpdatedAtUtc = updatedAtUtc.ToUniversalTime();
        }

        internal RemoteConfigSnapshot(RemoteConfigPayload payload)
        {
            if (payload == null)
            {
                throw new System.ArgumentNullException(nameof(payload));
            }

            Values = payload.Values;
            Origin = RemoteConfigOrigin.Remote;
            UpdatedAtUtc = payload.FetchedAtUtc;
        }

        public bool TryGetValue(
            string key,
            out RemoteConfigValue value)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                value = default;
                return false;
            }

            return Values.TryGetValue(
                key.Trim(),
                out value);
        }

        public string GetString(string key)
        {
            return GetRequiredValue(key).GetString(key);
        }

        public bool GetBoolean(string key)
        {
            return GetRequiredValue(key).GetBoolean(key);
        }

        public long GetInteger(string key)
        {
            return GetRequiredValue(key).GetInteger(key);
        }

        public double GetNumber(string key)
        {
            return GetRequiredValue(key).GetNumber(key);
        }

        public string GetJson(string key)
        {
            return GetRequiredValue(key).GetJson(key);
        }

        internal bool HasSameValues(RemoteConfigSnapshot other)
        {
            if (other == null || Values.Count != other.Values.Count)
            {
                return false;
            }

            foreach (KeyValuePair<string, RemoteConfigValue> pair in Values)
            {
                if (!other.Values.TryGetValue(pair.Key, out RemoteConfigValue value) ||
                    !pair.Value.Equals(value))
                {
                    return false;
                }
            }

            return true;
        }

        private RemoteConfigValue GetRequiredValue(string key)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                throw new ArgumentException(
                    "Remote Config key cannot be empty.",
                    nameof(key));
            }

            string normalizedKey = key.Trim();
            if (!Values.TryGetValue(normalizedKey, out RemoteConfigValue value))
            {
                throw new KeyNotFoundException(
                    $"Remote Config key '{normalizedKey}' is not declared in the current schema.");
            }

            return value;
        }
    }

    public interface IRemoteConfigService
    {
        RemoteConfigSnapshot Current { get; }
        bool HasRemoteSource { get; }
        string LastError { get; }

        event Action<RemoteConfigSnapshot> Changed;

        Task<RemoteConfigSnapshot> RefreshAsync(
            CancellationToken cancellationToken = default);
    }
}
