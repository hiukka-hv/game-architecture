using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace UnityArchitect.Systems.RemoteConfig
{
    public interface IRemoteConfigSource
    {
        Task<RemoteConfigPayload> FetchAsync(
            CancellationToken cancellationToken = default);
    }

    public sealed class RemoteConfigPayload
    {
        public IReadOnlyDictionary<string, RemoteConfigValue> Values
        {
            get;
        }

        public DateTimeOffset FetchedAtUtc { get; }

        public RemoteConfigPayload(
            IReadOnlyDictionary<string, RemoteConfigValue> values,
            DateTimeOffset fetchedAtUtc)
        {
            Values = RemoteConfigValues.Normalize(
                values,
                nameof(values));

            if (fetchedAtUtc == default)
            {
                throw new ArgumentException(
                    "Remote Config fetch timestamp is required.",
                    nameof(fetchedAtUtc));
            }

            FetchedAtUtc = fetchedAtUtc.ToUniversalTime();
        }
    }
}
