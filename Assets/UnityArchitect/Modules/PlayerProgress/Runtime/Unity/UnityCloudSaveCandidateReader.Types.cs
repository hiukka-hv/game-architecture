using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Threading;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace UnityArchitect.Platforms.Unity.PlayerProgress
{
    internal sealed partial class UnityCloudSaveCandidateReader
    {
        internal enum Status
        {
            ObservedEmpty,
            ObservedCandidates,
            Incomplete,
            InvalidResponse,
            LimitExceeded,
            StaleSession,
            Canceled,
            Timeout
        }

        internal sealed class Session
        {
            internal Session(
                string projectId,
                string environmentId,
                string subject,
                string accessToken,
                long generation)
            {
                if (!IsIdentifier(projectId) || !IsIdentifier(environmentId) || !IsIdentifier(subject) ||
                    string.IsNullOrWhiteSpace(accessToken))
                {
                    throw new ArgumentException("Invalid captured Cloud Save session.");
                }
                ProjectId = projectId;
                EnvironmentId = environmentId;
                Subject = subject;
                AccessToken = accessToken;
                Generation = generation;
            }

            internal string ProjectId { get; }
            internal string EnvironmentId { get; }
            internal string Subject { get; }
            internal string AccessToken { get; }
            internal long Generation { get; }

            private static bool IsIdentifier(string value)
            {
                if (string.IsNullOrEmpty(value) || value.Length > MaximumIdentifierLength)
                {
                    return false;
                }
                foreach (char character in value)
                {
                    if (!(character >= 'a' && character <= 'z') && !(character >= 'A' && character <= 'Z') &&
                        !(character >= '0' && character <= '9') && character != '-' && character != '_')
                    {
                        return false;
                    }
                }
                return true;
            }
        }

        internal sealed class Candidate
        {
            internal Candidate(string key, string writeLock, string payload)
            {
                Key = key;
                WriteLock = writeLock;
                Payload = payload;
            }

            internal string Key { get; }
            internal string WriteLock { get; }
            internal string Payload { get; }
        }

        internal sealed class Observation
        {
            internal Observation(Status status, List<Candidate> candidates = null)
            {
                State = status;
                Candidates = (candidates ?? new List<Candidate>()).AsReadOnly();
            }

            internal Status State { get; }
            internal ReadOnlyCollection<Candidate> Candidates { get; }
        }

        private sealed class ReadBudget
        {
            internal int PageCount { get; set; }
            internal int KeyCount { get; set; }
        }

        private sealed class ReadFailure : Exception
        {
            internal ReadFailure(Status status)
            {
                Status = status;
            }

            internal Status Status { get; }
        }
    }
}
