using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

[assembly: InternalsVisibleTo("UnityArchitect.Game.Tests")]

namespace UnityArchitect.Platforms.Unity.PlayerProgress
{
    internal sealed class UnityCloudSaveCandidateReader
    {
        internal const string CandidatePrefix = "player_progress_candidate_v1_";
        internal const int MaximumResponseBytes = 256 * 1024;
        internal const int MaximumCandidateBytes = 128 * 1024;
        private static readonly UTF8Encoding StrictUtf8 = new UTF8Encoding(false, true);
        private readonly ICloudSaveHttpTransport _transport;
        private readonly UnityCloudSaveCapacityOptions _options;
        private readonly UnityCloudSaveTimingOptions _timing;

        internal UnityCloudSaveCandidateReader(ICloudSaveHttpTransport transport)
            : this(transport, UnityCloudSaveCapacityOptions.Legacy(1024 * 1024))
        {
        }

        internal UnityCloudSaveCandidateReader(ICloudSaveHttpTransport transport,
            UnityCloudSaveCapacityOptions options, UnityCloudSaveTimingOptions timing = null)
        {
            _options = options ?? throw new ArgumentNullException(nameof(options));
            _timing = timing ?? new UnityCloudSaveTimingOptions();
            _transport = transport ?? throw new ArgumentNullException(nameof(transport));
        }

        internal async Task<Observation> ReadAsync(
            Session session,
            Func<long> currentGeneration,
            CancellationToken cancellationToken = default)
        {
            if (session == null || currentGeneration == null)
            {
                throw new ArgumentNullException(session == null ? nameof(session) : nameof(currentGeneration));
            }

            Stopwatch elapsed = Stopwatch.StartNew();
            try
            {
                ReadBudget budget = new ReadBudget();
                Dictionary<string, string> candidates = await DiscoverAsync(
                    session, currentGeneration, budget, elapsed, cancellationToken).ConfigureAwait(false);

                List<Candidate> loaded = new List<Candidate>(candidates.Count);
                long combinedBytes = 0;
                foreach (KeyValuePair<string, string> candidate in candidates)
                {
                    // One bounded item response at a time; never fetch unrelated player values.
                    JObject body = await GetAsync(
                        session, currentGeneration, "items?keys=" + Uri.EscapeDataString(candidate.Key),
                        elapsed, cancellationToken).ConfigureAwait(false);
                    JArray results = RequireResults(body);
                    if (results.Count != 1 || HasNext(body) ||
                        RequireString(results[0], "key", 255) != candidate.Key ||
                        RequireString(results[0], "writeLock", 256) != candidate.Value)
                    {
                        return new Observation(Status.Incomplete);
                    }
                    JToken value = results[0]["value"];
                    if (value == null || value.Type != JTokenType.String)
                    {
                        return new Observation(Status.InvalidResponse);
                    }
                    string encodedValue = value.ToString(Formatting.None);
                    int length = StrictUtf8.GetByteCount(encodedValue);
                    combinedBytes += length;
                    if (length > _options.Capacity.MaximumEnvelopeBytes || combinedBytes > _options.MaximumReadBytes)
                    {
                        return new Observation(Status.LimitExceeded);
                    }
                    loaded.Add(new Candidate(candidate.Key, candidate.Value, (string)value));
                }
                // A candidate can appear, disappear or change after its payload was loaded.
                // Reuse the same operation budget and deadline for the final metadata traversal.
                Dictionary<string, string> confirmed = await DiscoverAsync(
                    session, currentGeneration, budget, elapsed, cancellationToken).ConfigureAwait(false);
                if (confirmed.Count != candidates.Count)
                {
                    return new Observation(Status.Incomplete);
                }
                foreach (KeyValuePair<string, string> candidate in candidates)
                {
                    if (!confirmed.TryGetValue(candidate.Key, out string writeLock) || writeLock != candidate.Value)
                    {
                        return new Observation(Status.Incomplete);
                    }
                }
                CheckSession(session, currentGeneration, cancellationToken);
                return new Observation(loaded.Count == 0 ? Status.ObservedEmpty : Status.ObservedCandidates, loaded);
            }
            catch (ReadFailure failure)
            {
                return new Observation(failure.Status);
            }
            catch (OperationCanceledException)
            {
                return new Observation(Status.Canceled);
            }
            catch (Exception)
            {
                // Parsing/provider exceptions can include private payloads. Expose only a stable status.
                return new Observation(Status.InvalidResponse);
            }
        }

        private async Task<Dictionary<string, string>> DiscoverAsync(
            Session session,
            Func<long> currentGeneration,
            ReadBudget budget,
            Stopwatch elapsed,
            CancellationToken cancellationToken)
        {
            Dictionary<string, string> candidates = new Dictionary<string, string>(StringComparer.Ordinal);
            HashSet<string> seenKeys = new HashSet<string>(StringComparer.Ordinal);
            string after = null;
            bool hasNext = true;
            while (hasNext)
            {
                if (budget.PageCount >= 32 || budget.KeyCount >= 2048)
                {
                    throw new ReadFailure(Status.LimitExceeded);
                }
                budget.PageCount++;
                JObject body = await GetAsync(
                    session, currentGeneration, "keys" +
                    (after == null ? "" : "?after=" + Uri.EscapeDataString(after)),
                    elapsed, cancellationToken).ConfigureAwait(false);
                JArray results = RequireResults(body);
                if (results.Count > 100)
                {
                    throw new ReadFailure(Status.InvalidResponse);
                }
                hasNext = HasNext(body);
                if (hasNext && results.Count == 0)
                {
                    throw new ReadFailure(Status.InvalidResponse);
                }
                foreach (JToken entry in results)
                {
                    string key = RequireString(entry, "key", 255);
                    if (!seenKeys.Add(key))
                    {
                        throw new ReadFailure(Status.Incomplete);
                    }
                    if (++budget.KeyCount > 2048)
                    {
                        throw new ReadFailure(Status.LimitExceeded);
                    }
                    if (after != null && string.CompareOrdinal(key, after) <= 0)
                    {
                        throw new ReadFailure(Status.InvalidResponse);
                    }
                    after = key;
                    if (!key.StartsWith(CandidatePrefix, StringComparison.Ordinal))
                    {
                        continue;
                    }
                    if (!IsCandidateKey(key))
                    {
                        throw new ReadFailure(Status.InvalidResponse);
                    }
                    candidates.Add(key, RequireString(entry, "writeLock", 256));
                    if (candidates.Count > 16)
                    {
                        throw new ReadFailure(Status.LimitExceeded);
                    }
                }
            }
            return candidates;
        }

        private async Task<JObject> GetAsync(
            Session session,
            Func<long> currentGeneration,
            string suffix,
            Stopwatch elapsed,
            CancellationToken cancellationToken)
        {
            CheckSession(session, currentGeneration, cancellationToken);
            TimeSpan remaining = _timing.ReadTimeout - elapsed.Elapsed;
            if (remaining <= TimeSpan.Zero)
            {
                throw new ReadFailure(Status.Timeout);
            }
            Uri uri = new Uri("https://" + UnityCloudSaveHttpTransport.ServiceHost +
                "/v1/data/projects/" + Uri.EscapeDataString(session.ProjectId) +
                "/players/" + Uri.EscapeDataString(session.Subject) + "/" + suffix);
            UnityCloudSaveHttpTransport.Response response = await _transport.GetAsync(
                uri, session.AccessToken, session.EnvironmentId, _options.MaximumResponseBytes, remaining,
                cancellationToken).ConfigureAwait(false);
            CheckSession(session, currentGeneration, cancellationToken);
            if (elapsed.Elapsed >= _timing.ReadTimeout)
            {
                throw new ReadFailure(Status.Timeout);
            }
            if (response == null)
            {
                throw new ReadFailure(Status.Incomplete);
            }
            switch (response.Failure)
            {
                case UnityCloudSaveHttpTransport.Error.Canceled:
                    throw new ReadFailure(Status.Canceled);
                case UnityCloudSaveHttpTransport.Error.Timeout:
                    throw new ReadFailure(Status.Timeout);
                case UnityCloudSaveHttpTransport.Error.TooLarge:
                    throw new ReadFailure(Status.LimitExceeded);
                case UnityCloudSaveHttpTransport.Error.None:
                    break;
                default:
                    throw new ReadFailure(Status.Incomplete);
            }
            if (response.StatusCode != 200)
            {
                throw new ReadFailure(Status.Incomplete);
            }
            if (response.Bytes.Length > _options.MaximumResponseBytes)
            {
                throw new ReadFailure(Status.LimitExceeded);
            }
            string json = StrictUtf8.GetString(response.Bytes);
            // Bound parser work before allocating a DOM; byte size alone does not bound container depth.
            using (JsonTextReader reader = new JsonTextReader(new StringReader(json)))
            {
                reader.MaxDepth = 16;
                int tokens = 0;
                while (reader.Read())
                {
                    if (++tokens > 8192 || reader.TokenType == JsonToken.Comment ||
                        reader.TokenType == JsonToken.Undefined || reader.TokenType == JsonToken.StartConstructor)
                    {
                        throw new ReadFailure(Status.InvalidResponse);
                    }
                }
            }
            using (JsonTextReader reader = new JsonTextReader(new StringReader(json)))
            {
                reader.MaxDepth = 16;
                reader.DateParseHandling = DateParseHandling.None;
                JObject body = JObject.Load(reader, new JsonLoadSettings
                {
                    DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error
                });
                if (reader.Read())
                {
                    throw new ReadFailure(Status.InvalidResponse);
                }
                return body;
            }
        }

        private static void CheckSession(Session session, Func<long> currentGeneration, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            if (currentGeneration() != session.Generation)
            {
                throw new ReadFailure(Status.StaleSession);
            }
        }

        private static JArray RequireResults(JObject body)
        {
            return body["results"] as JArray ?? throw new ReadFailure(Status.InvalidResponse);
        }

        private static bool HasNext(JObject body)
        {
            JObject links = body["links"] as JObject ?? throw new ReadFailure(Status.InvalidResponse);
            JToken next = links["next"];
            if (next == null || next.Type == JTokenType.Null)
            {
                return false;
            }
            if (next.Type != JTokenType.String || ((string)next).Length == 0)
            {
                throw new ReadFailure(Status.InvalidResponse);
            }
            // Presence only: never follow a provider-controlled URL with bearer credentials.
            return true;
        }

        private static string RequireString(JToken entry, string name, int maximumLength)
        {
            JToken value = (entry as JObject)?[name];
            if (value == null || value.Type != JTokenType.String ||
                string.IsNullOrEmpty((string)value) || ((string)value).Length > maximumLength)
            {
                throw new ReadFailure(Status.InvalidResponse);
            }
            return (string)value;
        }

        private static bool IsCandidateKey(string key)
        {
            if (key.Length != CandidatePrefix.Length + 32)
            {
                return false;
            }
            for (int index = CandidatePrefix.Length; index < key.Length; index++)
            {
                char character = key[index];
                if (!(character >= '0' && character <= '9') && !(character >= 'a' && character <= 'f'))
                {
                    return false;
                }
            }
            return true;
        }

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
                if (string.IsNullOrEmpty(value) || value.Length > 128)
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
