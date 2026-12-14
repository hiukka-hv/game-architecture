using System;

namespace UnityArchitect.Systems.Advertising
{
    public static class AdvertisingPlacementId
    {
        public static string Require(string value, string parameterName = "placementKey")
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                throw new ArgumentException("Advertising placement key cannot be empty.", parameterName);
            }

            string normalized = value.Trim();

            for (int index = 0; index < normalized.Length; index++)
            {
                if (char.IsWhiteSpace(normalized[index]))
                {
                    throw new ArgumentException("Advertising placement key cannot contain whitespace.", parameterName);
                }
            }

            return normalized;
        }
    }
}
