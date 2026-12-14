namespace UnityArchitect.Platforms.Unity.Analytics
{
    /// <summary>Whether a player is asked before analytics collects.</summary>
    public enum AnalyticsConsentMode
    {
        /// <summary>Collects from the first launch; no consent prompt.</summary>
        NeverAsk = 0,

        /// <summary>Asks every player through the game's analytics consent prompt and collects only after consent.</summary>
        AlwaysAsk = 1
    }
}
