using Newtonsoft.Json.Linq;

namespace Game.Server.PlayerProgress
{
    public sealed class PlayerProgressLookupPolicy
    {
        public const string PolicyKey = "player_progress_qa_lookup";
        public const int MaximumResponseBytes = 2 * 1024 * 1024;
        public const int MaximumExecutionMilliseconds = 15000;
        public const int PolicyResponseBytes = 65536;
        public const int PolicyTimeoutMilliseconds = 5000;
        public const int MaximumCandidates = 16;
        public const int MaximumKeyPageSize = 100;

        public int Pages { get; }
        public int Keys { get; }
        public int Candidates { get; }
        public int EnvelopeBytes { get; }
        public int ReadBytes { get; }
        public int ResponseBytes { get; }
        public int TimeoutMilliseconds { get; }

        private PlayerProgressLookupPolicy(JObject limits)
        {
            Pages = Positive(limits, "pages");
            Keys = Positive(limits, "keys");
            Candidates = Positive(limits, "candidates");
            EnvelopeBytes = Positive(limits, "envelopeBytes");
            ReadBytes = Positive(limits, "readBytes");
            ResponseBytes = Positive(limits, "responseBytes");
            TimeoutMilliseconds = Positive(limits, "timeoutMs");
            if (Candidates > MaximumCandidates || ResponseBytes > MaximumResponseBytes ||
                TimeoutMilliseconds > MaximumExecutionMilliseconds)
            {
                throw new InvalidOperationException("QA policy exceeds service limits.");
            }
        }

        public static PlayerProgressLookupPolicy Parse(JObject response, string projectId, string environmentId)
        {
            JToken? next = response["links"]?["next"];
            bool hasInvalidContinuation = next != null && next.Type != JTokenType.Null &&
                (next.Type != JTokenType.String || !string.IsNullOrEmpty((string?)next));
            if (response["results"] is not JArray results || results.Count != 1 ||
                (string?)results[0]["key"] != PolicyKey || hasInvalidContinuation ||
                results[0]["value"] is not JObject value ||
                value["enabled"]?.Type != JTokenType.Boolean || (bool?)value["enabled"] != true ||
                (string?)value["projectId"] != projectId || (string?)value["environmentId"] != environmentId ||
                value["limits"] is not JObject limits)
            {
                throw new InvalidOperationException("QA caller is not authorized.");
            }
            return new PlayerProgressLookupPolicy(limits);
        }

        public static string RequireIdentifier(string? value, int maximum = 512)
        {
            if (string.IsNullOrWhiteSpace(value) || value != value.Trim() || value.Length > maximum)
            {
                throw new ArgumentException("Invalid lookup identity.");
            }
            return value;
        }

        private static int Positive(JObject limits, string key)
        {
            JToken? token = limits[key];
            if (token?.Type != JTokenType.Integer || !long.TryParse(token.ToString(), out long number) ||
                number <= 0 || number > int.MaxValue)
            {
                throw new InvalidOperationException("QA capacity policy is invalid.");
            }
            return (int)number;
        }
    }
}
