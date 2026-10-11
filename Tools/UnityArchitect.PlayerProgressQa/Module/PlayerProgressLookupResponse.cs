using Newtonsoft.Json;

namespace Game.Server.PlayerProgress
{
    public sealed class PlayerProgressLookupResponse
    {
        [JsonProperty("version")]
        public int Version => 1;
        [JsonProperty("projectId")]
        public string ProjectId { get; }
        [JsonProperty("environmentId")]
        public string EnvironmentId { get; }
        [JsonProperty("playerId")]
        public string PlayerId { get; }
        [JsonProperty("status")]
        public string Status { get; }
        [JsonProperty("entries")]
        public IReadOnlyList<Entry> Entries { get; }

        public PlayerProgressLookupResponse(string projectId, string environmentId, string playerId,
            string status, IEnumerable<Entry>? entries = null)
        {
            ProjectId = projectId;
            EnvironmentId = environmentId;
            PlayerId = playerId;
            Status = status;
            Entries = Array.AsReadOnly(entries?.ToArray() ?? Array.Empty<Entry>());
        }

        public sealed class Entry
        {
            [JsonProperty("key")]
            public string Key { get; }
            [JsonProperty("writeLock")]
            public string WriteLock { get; }
            [JsonProperty("payload")]
            public string Payload { get; }

            public Entry(string key, string writeLock, string payload)
            {
                Key = key;
                WriteLock = writeLock;
                Payload = payload;
            }
        }
    }
}
