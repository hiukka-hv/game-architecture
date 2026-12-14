using System;

namespace UnityArchitect.Systems.Advertising
{
    internal static class AdvertisingTelemetryValue
    {
        public static string RequireProviderKey(string value, string parameterName)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                throw new ArgumentException("Advertising provider key cannot be empty.", parameterName);
            }

            return value.Trim();
        }
    }
}
