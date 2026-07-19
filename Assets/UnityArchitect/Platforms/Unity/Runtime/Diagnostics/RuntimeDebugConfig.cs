using System;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Diagnostics
{
    [CreateAssetMenu(
        fileName = "RuntimeDebugConfig",
        menuName = "Unity Architect/Debug/Runtime Debug Config")]
    public sealed class RuntimeDebugConfig : ScriptableObject
    {
        [SerializeField]
        private bool enabledInDevelopmentBuild = true;

        [SerializeField]
        private bool enabledInReleaseBuild;

        [SerializeField]
        private bool startOpen;

        [Range(0.75f, 2f)]
        [SerializeField]
        private float uiScale = 1f;

        [Range(0.1f, 2f)]
        [SerializeField]
        private float refreshInterval = 0.25f;

        [SerializeField]
        private bool showPerformanceSummary = true;

        public bool StartOpen => startOpen;
        public float UiScale => uiScale;
        public float RefreshInterval => refreshInterval;
        public bool ShowPerformanceSummary => showPerformanceSummary;

        public bool ShouldEnable()
        {
            return enabledInReleaseBuild ||
                   enabledInDevelopmentBuild &&
                   (Debug.isDebugBuild || Application.isEditor);
        }

        public void Validate()
        {
            if (float.IsNaN(uiScale) ||
                float.IsInfinity(uiScale) ||
                uiScale < 0.75f ||
                uiScale > 2f)
            {
                throw new InvalidOperationException(
                    "Runtime debug UI scale must be between 0.75 and 2.");
            }

            if (float.IsNaN(refreshInterval) ||
                float.IsInfinity(refreshInterval) ||
                refreshInterval < 0.1f ||
                refreshInterval > 2f)
            {
                throw new InvalidOperationException(
                    "Runtime debug refresh interval must be between 0.1 and 2 seconds.");
            }
        }
    }
}
