using System;

namespace UnityArchitect.Systems.Authentication
{
    /// <summary>Transient credential for one cloud exchange. Never serialize or log its secret.</summary>
    public sealed class PlayerLoginCredential : IDisposable
    {
        private string _secret;

        public PlayerLoginCredential(string providerId, string kind, string secret)
        {
            if (string.IsNullOrWhiteSpace(providerId) || string.IsNullOrWhiteSpace(kind) ||
                string.IsNullOrWhiteSpace(secret))
            {
                throw new ArgumentException("A login credential requires provider, kind and secret.");
            }
            ProviderId = providerId;
            Kind = kind;
            _secret = secret;
        }

        public string ProviderId { get; }
        public string Kind { get; }
        public string Secret => _secret ?? throw new ObjectDisposedException(nameof(PlayerLoginCredential));
        public void Dispose() => _secret = null;
        public override string ToString() => "Player login credential (redacted)";
    }
}
