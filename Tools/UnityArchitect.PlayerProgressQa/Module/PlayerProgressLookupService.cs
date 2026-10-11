using System.Diagnostics;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Game.Server.PlayerProgress
{
    public sealed class PlayerProgressLookupService
    {
        private const string CandidatePrefix = "player_progress_candidate_v1_";
        private readonly Func<string, int, TimeSpan, CancellationToken, Task<JObject>> _get;

        public PlayerProgressLookupService(Func<string, int, TimeSpan, CancellationToken, Task<JObject>> get)
        {
            _get = get ?? throw new ArgumentNullException(nameof(get));
        }

        public async Task<PlayerProgressLookupResponse> LookupAsync(string projectId, string environmentId,
            string callerId, string playerId, CancellationToken cancellationToken = default)
        {
            PlayerProgressLookupPolicy.RequireIdentifier(projectId);
            PlayerProgressLookupPolicy.RequireIdentifier(environmentId);
            PlayerProgressLookupPolicy.RequireIdentifier(callerId);
            PlayerProgressLookupPolicy.RequireIdentifier(playerId);
            Stopwatch elapsed = Stopwatch.StartNew();
            using CancellationTokenSource deadline =
                CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            deadline.CancelAfter(PlayerProgressLookupPolicy.MaximumExecutionMilliseconds);
            string root = "/v1/data/projects/" + Uri.EscapeDataString(projectId) + "/players/";
            PlayerProgressLookupResponse Result(string status,
                IEnumerable<PlayerProgressLookupResponse.Entry>? entries = null)
                => new PlayerProgressLookupResponse(projectId, environmentId, playerId, status, entries);
            try
            {
                deadline.Token.ThrowIfCancellationRequested();
                JObject grant = await _get(root + Uri.EscapeDataString(callerId) + "/protected/items?keys=" +
                    PlayerProgressLookupPolicy.PolicyKey, PlayerProgressLookupPolicy.PolicyResponseBytes,
                    TimeSpan.FromMilliseconds(PlayerProgressLookupPolicy.PolicyTimeoutMilliseconds), deadline.Token);
                PlayerProgressLookupPolicy policy = PlayerProgressLookupPolicy.Parse(grant, projectId, environmentId);
                double remaining = policy.TimeoutMilliseconds - elapsed.Elapsed.TotalMilliseconds;
                if (remaining <= 0)
                {
                    return Result("Incomplete");
                }
                deadline.CancelAfter(TimeSpan.FromMilliseconds(remaining));
                string source = root + Uri.EscapeDataString(playerId) + "/";
                long bytes = 0;
                long pages = 0;
                long keys = 0;
                async Task<JObject> Read(string path)
                {
                    deadline.Token.ThrowIfCancellationRequested();
                    double left = policy.TimeoutMilliseconds - elapsed.Elapsed.TotalMilliseconds;
                    if (left <= 0)
                    {
                        throw new TimeoutException();
                    }
                    JObject response = await _get(path, policy.ResponseBytes, TimeSpan.FromMilliseconds(left),
                        deadline.Token);
                    deadline.Token.ThrowIfCancellationRequested();
                    bytes += Encoding.UTF8.GetByteCount(response.ToString(Formatting.None));
                    if (bytes > policy.ReadBytes)
                    {
                        throw new InvalidOperationException("Read budget exceeded.");
                    }
                    return response;
                }
                async Task<Dictionary<string, string>> Discover()
                {
                    Dictionary<string, string> candidates = new Dictionary<string, string>(StringComparer.Ordinal);
                    HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
                    string? after = null;
                    while (true)
                    {
                        if (++pages > policy.Pages)
                        {
                            throw new InvalidOperationException("Page budget exceeded.");
                        }
                        JObject response = await Read(source + "keys" +
                            (after == null ? "" : "?after=" + Uri.EscapeDataString(after)));
                        bool more = !string.IsNullOrEmpty((string?)response["links"]?["next"]);
                        if (response["results"] is not JArray results ||
                            results.Count > PlayerProgressLookupPolicy.MaximumKeyPageSize || more && results.Count == 0)
                        {
                            throw new InvalidOperationException("Invalid key page.");
                        }
                        foreach (JToken item in results)
                        {
                            string key = PlayerProgressLookupPolicy.RequireIdentifier((string?)item["key"], 255);
                            if (!seen.Add(key) || after != null && string.CompareOrdinal(key, after) <= 0 ||
                                ++keys > policy.Keys)
                            {
                                throw new InvalidOperationException("Incomplete key observation.");
                            }
                            after = key;
                            if (key.StartsWith(CandidatePrefix, StringComparison.Ordinal))
                            {
                                string id = key.Substring(CandidatePrefix.Length);
                                if (id.Length != 32 || id.Any(c => !(c >= '0' && c <= '9') && !(c >= 'a' && c <= 'f')))
                                {
                                    throw new InvalidOperationException("Invalid candidate key.");
                                }
                                candidates.Add(key,
                                    PlayerProgressLookupPolicy.RequireIdentifier((string?)item["writeLock"], 256));
                                if (candidates.Count > policy.Candidates)
                                {
                                    throw new InvalidOperationException("Candidate budget exceeded.");
                                }
                            }
                        }
                        if (!more)
                        {
                            return candidates;
                        }
                        // Pagination URLs are untrusted; only the validated key cursor is reused.
                    }
                }
                Dictionary<string, string> observed = await Discover();
                List<PlayerProgressLookupResponse.Entry> entries = new List<PlayerProgressLookupResponse.Entry>();
                foreach (KeyValuePair<string, string> pair in observed)
                {
                    JObject response = await Read(source + "items?keys=" + Uri.EscapeDataString(pair.Key));
                    if (response["results"] is not JArray items || items.Count != 1 ||
                        !string.IsNullOrEmpty((string?)response["links"]?["next"]) ||
                        (string?)items[0]["key"] != pair.Key || (string?)items[0]["writeLock"] != pair.Value ||
                        items[0]["value"]?.Type != JTokenType.String)
                    {
                        return Result("Incomplete");
                    }
                    string payload = (string)items[0]["value"]!;
                    if (Encoding.UTF8.GetByteCount(payload) > policy.EnvelopeBytes)
                    {
                        return Result("LimitExceeded");
                    }
                    entries.Add(new PlayerProgressLookupResponse.Entry(pair.Key, pair.Value, payload));
                }
                Dictionary<string, string> confirmed = await Discover();
                if (observed.Count != confirmed.Count ||
                    observed.Any(pair => !confirmed.TryGetValue(pair.Key, out string? value) || value != pair.Value))
                {
                    return Result("Incomplete");
                }
                PlayerProgressLookupResponse complete = Result("Observed", entries);
                int size = Encoding.UTF8.GetByteCount(JsonConvert.SerializeObject(new { output = complete }));
                return size > policy.ResponseBytes ? Result("LimitExceeded") : complete;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return Result("Canceled");
            }
            catch (Exception)
            {
                // Failures never expose a partially collected snapshot or provider exception.
                return Result("Incomplete");
            }
        }
    }
}
