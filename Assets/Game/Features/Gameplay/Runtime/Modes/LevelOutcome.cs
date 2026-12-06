namespace Game.Gameplay
{
    /// <summary>
    /// A settled attempt, raised after the mode's win or lose delay: what result to show and which commands apply.
    /// Immutable.
    /// </summary>
    public sealed class LevelOutcome
    {
        public LevelOutcome(string modeId, int levelNumber, bool won, bool hasNext, bool canSkip)
        {
            ModeId = modeId;
            LevelNumber = levelNumber;
            Won = won;
            HasNext = hasNext;
            CanSkip = canSkip;
        }

        public string ModeId { get; }
        public int LevelNumber { get; }
        public bool Won { get; }
        public bool HasNext { get; }
        public bool CanSkip { get; }
    }
}
