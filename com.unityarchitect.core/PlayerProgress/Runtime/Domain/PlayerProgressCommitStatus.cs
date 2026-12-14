namespace UnityArchitect.Systems.PlayerProgress
{
    public enum PlayerProgressCommitStatus
    {
        Succeeded,
        Unchanged,
        NotFound,
        InvalidData,
        StaleDraft,
        Closed,
        LoadRejected
    }
}
