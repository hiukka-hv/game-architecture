using System;

namespace UnityArchitect.Systems.Privacy
{
    /// <summary>
    /// Validation of privacy purpose ids: non-empty and free of whitespace.
    /// </summary>
    public static class PrivacyPurposeId
    {
        /// <summary>Returns the trimmed id or throws <see cref="ArgumentException"/> when it is invalid.</summary>
        public static string Require(string value, string parameterName = "purposeId")
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                throw new ArgumentException("Privacy purpose id cannot be empty.", parameterName);
            }

            string normalized = value.Trim();

            for (int index = 0; index < normalized.Length; index++)
            {
                if (char.IsWhiteSpace(normalized[index]))
                {
                    throw new ArgumentException("Privacy purpose id cannot contain whitespace.", parameterName);
                }
            }

            return normalized;
        }
    }
}
