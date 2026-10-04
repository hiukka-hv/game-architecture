namespace UnityArchitect.Systems.PlayerProgress
{
    /// <summary>Durable observations only. None of these states grants permission to send or resend.</summary>
    public enum PlayerProgressUploadState
    {
        Prepared = 0,
        MayHaveSubmitted = 1,
        PayloadObserved = 2
    }
}
