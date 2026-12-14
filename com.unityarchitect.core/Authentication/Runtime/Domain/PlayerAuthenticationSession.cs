using System;

namespace UnityArchitect.Systems.Authentication
{
    /// <summary>Historical, credential-free identity. Obtain CurrentSession again before using it.</summary>
    public sealed class PlayerAuthenticationSession
    {
        public PlayerAuthenticationSession(string authority, string environmentId, string subjectId, string providerId)
        {
            Authority = RequireIdentity(authority, nameof(authority));
            EnvironmentId = RequireIdentity(environmentId, nameof(environmentId));
            SubjectId = RequireIdentity(subjectId, nameof(subjectId));
            RequireIdentity(providerId, nameof(providerId));
            bool isSegmentStart = true;
            foreach (char character in providerId)
            {
                if (character == '.' && !isSegmentStart)
                {
                    isSegmentStart = true;
                    continue;
                }
                if (!(character >= 'a' && character <= 'z') &&
                    (isSegmentStart || !(character >= '0' && character <= '9')))
                {
                    throw new ArgumentException("Provider ID must use lowercase dotted segments.", nameof(providerId));
                }
                isSegmentStart = false;
            }
            if (isSegmentStart || providerId.Length > 64)
            {
                throw new ArgumentException(
                    "Provider ID must be complete and at most 64 characters.", nameof(providerId));
            }
            ProviderId = providerId;
        }

        public string Authority { get; }
        public string EnvironmentId { get; }
        public string SubjectId { get; }
        public string ProviderId { get; }

        private static string RequireIdentity(string value, string parameter)
        {
            if (string.IsNullOrWhiteSpace(value) || value.Length > 512 || value != value.Trim())
            {
                throw new ArgumentException("Identity must be nonblank, unpadded and bounded.", parameter);
            }
            return value;
        }
    }
}
