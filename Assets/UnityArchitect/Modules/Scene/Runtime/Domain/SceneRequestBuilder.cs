using System;

namespace UnityArchitect.Systems.Scene
{
    public sealed class SceneRequestBuilder
    {
        private readonly string _sceneId;

        private bool _activateOnLoad;
        private bool _setActiveScene;
        private IProgress<float> _progress;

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

            if (!string.Equals(
                    sceneId,
                    sceneId.Trim(),
                    StringComparison.Ordinal))
            {
                throw new ArgumentException(
                    "Scene id cannot contain leading or trailing whitespace.",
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

        public SceneRequestBuilder WithProgress(
            IProgress<float> progress)
        {
            _progress = progress
                ?? throw new ArgumentNullException(nameof(progress));

            return this;
        }

        public SceneRequest Build()
        {
            return new SceneRequest(
                _sceneId,
                _activateOnLoad,
                _setActiveScene,
                _progress);
        }
    }
}
