
namespace UnityArchitect.Systems.Quality
{
    /// <summary>
    /// Outcome of an attempt to apply a quality preset.
    /// </summary>
    public enum QualityApplyResult
    {
        /// <summary>The preset was applied.</summary>
        Applied = 0,

        /// <summary>The engine already used the preset's settings; nothing changed.</summary>
        Unchanged = 1,

        /// <summary>No preset with that id is available in this build.</summary>
        PresetNotFound = 2,

        /// <summary>The call was not made on the Unity main thread.</summary>
        WrongThread = 3,

        /// <summary>The engine rejected the change; the previous settings were restored on a best-effort basis.</summary>
        Failed = 4
    }
}
