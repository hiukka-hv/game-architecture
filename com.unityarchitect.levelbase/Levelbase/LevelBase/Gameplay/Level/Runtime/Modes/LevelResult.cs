namespace Game.Gameplay
{
    /// <summary>How an attempt ended, as analytics reports it.</summary>
    public static class LevelResult
    {
        public const string Win = "win";
        public const string Lose = "lose";

        /// <summary>The player left the attempt (home or another level) before it was won or lost.</summary>
        public const string Quit = "quit";

        /// <summary>The player restarted the level before the attempt was won or lost.</summary>
        public const string Replay = "replay";
    }
}
