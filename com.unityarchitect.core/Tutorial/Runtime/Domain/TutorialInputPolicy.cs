namespace UnityArchitect.Systems.Tutorial
{
    /// <summary>Which taps reach the game while a step shows.</summary>
    public enum TutorialInputPolicy
    {
        /// <summary>Every tap reaches the game.</summary>
        None,

        /// <summary>Only taps on the step's target reach the game.</summary>
        TargetOnly,

        /// <summary>No tap reaches the game; a tap only counts for the tutorial.</summary>
        BlockAll,
    }
}
