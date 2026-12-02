
namespace UnityArchitect.Systems.Advertising
{
    public readonly struct AdvertisingAccessDecision
    {
        public bool Allowed { get; }
        public string Reason { get; }

        public AdvertisingAccessDecision(bool allowed, string reason = null)
        {
            Allowed = allowed;
            Reason = reason ?? string.Empty;
        }

        public static AdvertisingAccessDecision Allow()
        {
            return new AdvertisingAccessDecision(true);
        }

        public static AdvertisingAccessDecision Block(string reason)
        {
            return new AdvertisingAccessDecision(false, reason);
        }
    }
}
