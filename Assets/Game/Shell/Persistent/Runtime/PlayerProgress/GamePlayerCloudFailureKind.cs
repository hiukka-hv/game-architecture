namespace Game.Persistent
{
    internal enum GamePlayerCloudFailureKind
    {
        InvalidState,
        Authentication,
        Provider,
        LocalPersistence,
        InvalidData,
        Conflict,
        Capacity,
        Canceled,
        Timeout,
        Recovery,
        Unknown
    }
}
