using System;

namespace UnityArchitect.Systems.PlayerProgress
{
    public sealed class PlayerProgressSection
    {
        private readonly byte[] _payload;

        public PlayerProgressSection(string id, int schemaVersion, byte[] payload)
        {
            if (string.IsNullOrWhiteSpace(id) || id.Length > 128 ||
                !string.Equals(id, id.Trim(), StringComparison.Ordinal))
            {
                throw new ArgumentException(
                    "Section ID must be nonblank, unpadded and at most 128 characters.", nameof(id));
            }
            if (schemaVersion < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(schemaVersion));
            }
            if (payload == null || payload.Length == 0)
            {
                throw new ArgumentException("Section payload must not be empty.", nameof(payload));
            }
            Id = id;
            SchemaVersion = schemaVersion;
            _payload = (byte[])payload.Clone();
        }

        public string Id { get; }
        public int SchemaVersion { get; }
        public int PayloadSize => _payload.Length;

        public byte[] CopyPayload()
        {
            return (byte[])_payload.Clone();
        }

        internal bool ContentEquals(PlayerProgressSection other)
        {
            if (Id != other.Id || SchemaVersion != other.SchemaVersion || PayloadSize != other.PayloadSize)
            {
                return false;
            }
            for (int index = 0; index < _payload.Length; index++)
            {
                if (_payload[index] != other._payload[index])
                {
                    return false;
                }
            }
            return true;
        }
    }
}
