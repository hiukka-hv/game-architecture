namespace UnityArchitect.Systems.Advertising
{
    /// <summary>
    /// Exposes an optional provider-specific API without adding vendor types to
    /// the provider-neutral advertising contract.
    /// </summary>
    public interface IAdvertisingProviderExtensionResolver
    {
        bool TryGetProviderExtension<T>(
            string providerKey,
            out T extension)
            where T : class;
    }

    /// <summary>
    /// Identifies a routed gateway so provider extensions cannot be returned
    /// for the wrong provider.
    /// </summary>
    public interface IAdvertisingProviderGateway
    {
        string ProviderKey { get; }
    }
}
