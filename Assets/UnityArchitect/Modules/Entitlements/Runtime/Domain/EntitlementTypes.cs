using System;

namespace UnityArchitect.Systems.Entitlements
{
    public enum EntitlementServiceState
    {
        Uninitialized = 0,
        Initializing = 1,
        Ready = 2,
        Degraded = 3,
        Failed = 4,
        Disposed = 5
    }

    public enum EntitlementAccessState
    {
        Unknown = 0,
        Inactive = 1,
        Active = 2,
        Expired = 3
    }

    public static class EntitlementId
    {
        public static string Require(
            string value,
            string parameterName = "entitlementId")
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                throw new ArgumentException(
                    "Entitlement id cannot be empty.",
                    parameterName);
            }

            string normalized = value.Trim();

            for (int index = 0; index < normalized.Length; index++)
            {
                if (char.IsWhiteSpace(normalized[index]))
                {
                    throw new ArgumentException(
                        "Entitlement id cannot contain whitespace.",
                        parameterName);
                }
            }

            return normalized;
        }
    }
}
