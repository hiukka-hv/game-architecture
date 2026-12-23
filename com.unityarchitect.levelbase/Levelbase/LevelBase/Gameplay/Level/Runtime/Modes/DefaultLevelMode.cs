using System;

namespace Game.Gameplay
{
    /// <summary>
    /// The mode used when no mode is chosen: it adds no rules, so the level's own components
    /// (<see cref="ILevelSessionReceiver"/>) drive the attempt and report its outcome.
    /// </summary>
    [Serializable]
    public sealed class DefaultLevelMode : LevelMode
    {
    }
}
