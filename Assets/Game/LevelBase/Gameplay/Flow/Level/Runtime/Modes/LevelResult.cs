namespace Game.Gameplay
{
    /// <summary>How an attempt ended, as analytics reports it.</summary>
    public static class LevelResult
    {
        public const string Win = "win";
        public const string Lose = "lose";

        /// <summary>The player left the attempt (home, retry or another level) before it was won or lost.</summary>
        public const string Quit = "quit";
    }
}
