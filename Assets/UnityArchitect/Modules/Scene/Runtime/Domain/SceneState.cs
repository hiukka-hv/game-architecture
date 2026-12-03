namespace UnityArchitect.Systems.Scene
{
    /// <summary>How far a scene has progressed; each state includes the ones before it.</summary>
    public enum SceneState
    {
        /// <summary>The scene is not loaded.</summary>
        Unloaded = 0,

        /// <summary>The scene is loaded but its content is not activated.</summary>
        Loaded = 1,

        /// <summary>The scene content is activated but its root is not initialized.</summary>
        ContentActivated = 2,

        /// <summary>The scene root is initialized but not entered.</summary>
        Initialized = 3,

        /// <summary>The scene root is entered.</summary>
        Entered = 4
    }
}
