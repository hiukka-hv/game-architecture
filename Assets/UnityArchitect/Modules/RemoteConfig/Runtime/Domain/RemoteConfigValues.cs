using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace UnityArchitect.Systems.RemoteConfig
{
    internal static class RemoteConfigValues
    {
        public static IReadOnlyDictionary<string, RemoteConfigValue>
            Normalize(IReadOnlyDictionary<string, RemoteConfigValue> values, string parameterName)
        {
            if (values == null)
            {
                throw new ArgumentNullException(parameterName);
            }

            Dictionary<string, RemoteConfigValue> normalized =
                new Dictionary<string, RemoteConfigValue>(StringComparer.Ordinal);

            foreach (KeyValuePair<string, RemoteConfigValue> pair
                     in values)
            {
                if (string.IsNullOrWhiteSpace(pair.Key))
                {
                    throw new ArgumentException("Remote Config key cannot be empty.", parameterName);
                }

                string key = pair.Key.Trim();
                pair.Value.Validate(key);

                if (normalized.ContainsKey(key))
                {
                    throw new ArgumentException(
                        $"Remote Config key '{key}' is registered more " +
                        "than once after normalization.",
                        parameterName);
                }

                normalized.Add(key, pair.Value);
            }

            return new ReadOnlyDictionary<
                string,
                RemoteConfigValue>(normalized);
        }
    }
}
