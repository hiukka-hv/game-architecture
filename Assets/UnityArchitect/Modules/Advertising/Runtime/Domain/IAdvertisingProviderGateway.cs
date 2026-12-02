

namespace UnityArchitect.Systems.Advertising
{
    /// <summary>
    /// Identifies a routed gateway so provider extensions cannot be returned
    /// for the wrong provider.
    /// </summary>
    public interface IAdvertisingProviderGateway
    {
        string ProviderKey { get; }
    }
}
