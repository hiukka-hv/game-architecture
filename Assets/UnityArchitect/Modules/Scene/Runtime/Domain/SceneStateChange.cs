namespace UnityArchitect.Systems.Scene
{
    /// <summary>A scene moved from one <see cref="SceneState"/> to another.</summary>
    public readonly struct SceneStateChange
    {
        public SceneStateChange(string sceneId, SceneState previous, SceneState current)
        {
            SceneId = sceneId;
            Previous = previous;
            Current = current;
        }

        public string SceneId { get; }

        public SceneState Previous { get; }

        public SceneState Current { get; }
    }
}
