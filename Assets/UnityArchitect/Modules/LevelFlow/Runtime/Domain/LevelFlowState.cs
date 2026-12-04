namespace UnityArchitect.Systems.LevelFlow
{
    public enum LevelFlowState
    {
        Idle,
        Loading,
        Playing,
        AwaitingRevive,
        Reviving,
        SavingWin,
        WinPendingSave,
        Won,
        Lost,
        LoadFailed
    }
}
