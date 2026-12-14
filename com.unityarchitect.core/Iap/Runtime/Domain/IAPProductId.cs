using System;

namespace UnityArchitect.Systems.IAP
{
    /// <summary>
    /// Validates and normalizes product ids.
    /// </summary>
    public static class IAPProductId
    {
        public static string Require(string value, string parameterName = "productId")
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                throw new ArgumentException("IAP product id cannot be empty.", parameterName);
            }

            string normalized = value.Trim();

            for (int index = 0; index < normalized.Length; index++)
            {
                if (char.IsWhiteSpace(normalized[index]))
                {
                    throw new ArgumentException("IAP product id cannot contain whitespace.", parameterName);
                }
            }

            return normalized;
        }
    }
}
