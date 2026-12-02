
namespace UnityArchitect.Systems.Privacy
{
    /// <summary>The recorded consent decision for a purpose.</summary>
    public enum PrivacyConsentStatus
    {
        /// <summary>No decision is known yet.</summary>
        Unknown = 0,

        /// <summary>Consent is not required for the purpose.</summary>
        NotRequired = 1,

        /// <summary>The user allowed the purpose.</summary>
        Granted = 2,

        /// <summary>The user refused the purpose.</summary>
        Denied = 3
    }
}
