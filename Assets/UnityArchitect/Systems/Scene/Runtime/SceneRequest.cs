using System;

namespace UnityArchitect.Systems.Scene
{
    public sealed class SceneRequest
    {
        public string SceneId { get; }

        public bool ActivateOnLoad { get; }

        public bool SetActiveScene { get; }

        public IProgress<float> Progress { get; }

        public SceneRequest(
            string sceneId,
            bool activateOnLoad,
            bool setActiveScene,
            IProgress<float> progress = null)
        {
            if (string.IsNullOrWhiteSpace(sceneId))
            {
                throw new ArgumentException(
                    "Scene id cannot be null or whitespace.",
                    nameof(sceneId));
            }

            if (setActiveScene && !activateOnLoad)
            {
                throw new ArgumentException(
                    "A scene must be activated on load before it can become the active scene.",
                    nameof(setActiveScene));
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

            SceneId = sceneId;
            ActivateOnLoad = activateOnLoad;
            SetActiveScene = setActiveScene;
            Progress = progress;
        }
    }
}
