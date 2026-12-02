namespace UnityArchitect.Systems.Advertising
{
    /// <summary>
    /// A gateway that needs to know whether the app or the SDK owns the consent flow.
    /// </summary>
    public interface IAdvertisingConsentOwnershipAwareGateway
    {
        /// <summary>Tells the gateway who collects advertising consent.</summary>
        void ConfigureConsentOwnership(bool ownsAdvertisingConsent);
    }
}
