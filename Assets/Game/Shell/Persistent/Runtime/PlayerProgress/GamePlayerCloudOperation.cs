namespace Game.Persistent
{
    internal enum GamePlayerCloudOperation
    {
        Check,
        RequestLoad,
        Defer,
        ConfirmLoad,
        InitialSave,
        Save,
        SaveLocal,
        RetryRecovery
    }
}
