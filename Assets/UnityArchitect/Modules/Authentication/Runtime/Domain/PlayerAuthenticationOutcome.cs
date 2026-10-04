namespace UnityArchitect.Systems.Authentication
{
    public enum PlayerAuthenticationOutcome
    {
        SignedIn,
        SignedOut,
        Canceled,
        CleanupPending,
        Busy,
        Failed,
        RecoveryRequired,
        RequiresSignOut,
        Closed,
        NoSavedSession,
        SessionExpired,
        RestoreUnavailable
    }
}
