using System;

namespace UnityArchitect.Systems.Scene
{
    public sealed class SceneRequestBuilder
    {
        private readonly string _sceneId;

        private bool _activateOnLoad;
        private bool _setActiveScene;

        public SceneRequestBuilder(
            string sceneId)
        {
            if (string.IsNullOrWhiteSpace(
                    sceneId))
            {
                throw new ArgumentException(
                    "Scene id cannot be empty.",
                    nameof(sceneId));
            }

            _sceneId = sceneId;
        }

        public SceneRequestBuilder ActivateOnLoad()
        {
            _activateOnLoad = true;

            return this;
        }

        public SceneRequestBuilder SetActiveScene()
        {
            _setActiveScene = true;
            _activateOnLoad = true;

            return this;
        }

        public SceneRequest Build()
        {
            return new SceneRequest(
                _sceneId,
                _activateOnLoad,
                _setActiveScene);
        }
    }
}