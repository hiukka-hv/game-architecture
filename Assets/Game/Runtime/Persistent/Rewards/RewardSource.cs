namespace Game.Rewards
{
    /// <summary>
    /// Why a reward was given; it goes to analytics as the earn reason. Features may use their own lowercase
    /// sources; these are the ones the template uses.
    /// </summary>
    public static class RewardSource
    {
        public const string LevelWin = "level_win";
        public const string Mission = "mission";
        public const string RewardedAd = "rewarded_ad";
        public const string Purchase = "purchase";
        public const string Gift = "gift";

        /// <summary>QA grants from the debug popup: tracked apart so they never look like real earnings.</summary>
        public const string Debug = "debug";
    }
}
