namespace UnityArchitect.Systems.PlayerProgress
{
    public enum PlayerProgressPreparationStatus
    {
        Succeeded = 0,
        MissingSection = 1,
        NewerSchema = 2,
        MigrationMissing = 3,
        InvalidData = 4,
        PayloadTooLarge = 5
    }
}
