using System;

namespace UnityArchitect.Systems.Privacy
{
    public enum PrivacyConsentServiceState
    {
        Uninitialized = 0,
        Initializing = 1,
        Ready = 2,
        Degraded = 3,
        Failed = 4,
        Disposed = 5
    }

    public enum PrivacyConsentStatus
    {
        Unknown = 0,
        NotRequired = 1,
        Granted = 2,
        Denied = 3
    }

    public static class PrivacyPurposeId
    {
        public static string Require(
            string value,
            string parameterName = "purposeId")
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                throw new ArgumentException(
                    "Privacy purpose id cannot be empty.",
                    parameterName);
            }

            string normalized = value.Trim();

            for (int index = 0; index < normalized.Length; index++)
            {
                if (char.IsWhiteSpace(normalized[index]))
                {
                    throw new ArgumentException(
                        "Privacy purpose id cannot contain whitespace.",
                        parameterName);
                }
            }

            return normalized;
        }
    }
}
