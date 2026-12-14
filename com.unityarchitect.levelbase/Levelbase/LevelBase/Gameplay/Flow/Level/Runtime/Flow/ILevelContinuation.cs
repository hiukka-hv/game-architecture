namespace Game.Gameplay
{
    /// <summary>
    /// The level Play opens next, readable outside gameplay (a Menu's "Level 10" button). Application scope;
    /// main thread only.
    /// </summary>
    public interface ILevelContinuation
    {
        /// <summary>The player level the selected mode continues with, or 0 before the player's progress is open.</summary>
        int NextLevelNumber { get; }
    }
}
