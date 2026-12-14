namespace UnityArchitect.Systems.PlayerProgress
{
    public enum PlayerProgressCloudReadStatus
    {
        ObservedEmpty,
        ObservedCandidates,
        Incomplete,
        InvalidData,
        UnsupportedVersion,
        IdentityMismatch,
        LimitExceeded,
        StaleSession,
        Canceled,
        Timeout
    }
}
