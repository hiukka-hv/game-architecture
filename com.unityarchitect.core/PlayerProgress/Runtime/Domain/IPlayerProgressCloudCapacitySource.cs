namespace UnityArchitect.Systems.PlayerProgress
{
    /// <summary>Optional capacity discovery on a captured write operation; legacy providers remain valid.</summary>
    public interface IPlayerProgressCloudCapacitySource
    {
        PlayerProgressCloudCapacity Capacity { get; }
    }
}
