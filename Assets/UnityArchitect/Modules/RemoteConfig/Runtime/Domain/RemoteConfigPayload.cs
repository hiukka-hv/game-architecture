using System;
using System.Collections.Generic;

namespace UnityArchitect.Systems.RemoteConfig
{
    /// <summary>
    /// Values of a provider fetch and its time; Issues names the keys that could not be read and keep their defaults.
    /// </summary>
    public sealed class RemoteConfigPayload
    {
        public IReadOnlyDictionary<string, RemoteConfigValue> Values
        {
            get;
        }

        public DateTimeOffset FetchedAtUtc { get; }

        public IReadOnlyList<string> Issues { get; }

        public RemoteConfigPayload(
            IReadOnlyDictionary<string, RemoteConfigValue> values,
            DateTimeOffset fetchedAtUtc,
            IReadOnlyList<string> issues = null)
        {
            Values = RemoteConfigValues.Normalize(values, nameof(values));

            if (fetchedAtUtc == default)
            {
                throw new ArgumentException("Remote Config fetch timestamp is required.", nameof(fetchedAtUtc));
            }

            FetchedAtUtc = fetchedAtUtc.ToUniversalTime();
            Issues = issues ?? Array.Empty<string>();
        }
    }
}
