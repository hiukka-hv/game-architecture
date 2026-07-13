namespace UnityArchitect.Systems.Scene
{
    public sealed class SceneRequest
    {
        public string SceneId { get; }

        public bool ActivateOnLoad { get; }

        public bool SetActiveScene { get; }

        public SceneRequest(
            string sceneId,
            bool activateOnLoad,
            bool setActiveScene)
        {
            SceneId = sceneId;
            ActivateOnLoad = activateOnLoad;
            SetActiveScene = setActiveScene;
        }
    }
}