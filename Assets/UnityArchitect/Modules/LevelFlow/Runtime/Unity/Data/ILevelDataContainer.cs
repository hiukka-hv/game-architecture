namespace UnityArchitect.Platforms.Unity.LevelFlow
{
    /// <summary>
    /// A participant that owns everything below it: it stores and restores its children itself, so
    /// <see cref="LevelData"/> does not visit participants inside its hierarchy.
    /// </summary>
    public interface ILevelDataContainer : ILevelDataParticipant
    {
    }
}
