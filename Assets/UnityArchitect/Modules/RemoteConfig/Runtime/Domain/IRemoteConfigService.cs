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
    }

    public interface IRemoteConfigService
    {
        RemoteConfigSnapshot Current { get; }
        bool HasRemoteSource { get; }
        string LastError { get; }

        Task<RemoteConfigSnapshot> RefreshAsync(
            CancellationToken cancellationToken = default);
    }
}
