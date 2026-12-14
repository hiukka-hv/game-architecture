
namespace UnityArchitect.Systems.Network
{
    /// <summary>Result of the last end-to-end connectivity check.</summary>
    public enum ConnectivityState
    {
        /// <summary>No check has completed yet.</summary>
        Unknown,

        /// <summary>A check is running.</summary>
        Checking,

        /// <summary>The platform reports no network interface.</summary>
        NoInterface,

        /// <summary>The probe endpoint answered as expected.</summary>
        Online,

        /// <summary>An interface exists but the Internet could not be reached.</summary>
        InternetUnreachable,

        /// <summary>The Internet is reachable but the probed service is not.</summary>
        ServiceUnavailable,

        /// <summary>The endpoint answered with something other than the expected response (for example a captive portal).</summary>
        UnexpectedResponse,

        /// <summary>The probe itself failed for an unclassified reason.</summary>
        ProbeFailed
    }
}
