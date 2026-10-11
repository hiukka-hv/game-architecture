using System;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Diagnostics
{
    [CreateAssetMenu(
        fileName = "DiagnosticsUiConfig",
        menuName = "Unity Architect/Diagnostics/UI Config")]
    public sealed class DiagnosticsUiConfig : ScriptableObject
    {
        [SerializeField]
        private bool startOpen;

        [SerializeField]
        private RuntimeDebugCorner fpsCorner = RuntimeDebugCorner.TopRight;

        [SerializeField]
        [Range(12, 96)]
        private int fpsFontSize = 28;

        [SerializeField]
        private Vector2 fpsOffset = new Vector2(16f, 16f);

        [Range(0.75f, 2f)]
        [SerializeField]
        private float uiScale = 1f;

        [SerializeField]
        [Range(360f, 600f)]
        private float referenceShortEdge = 420f;

        [Range(0.1f, 2f)]
        [SerializeField]
        private float refreshInterval = 0.25f;

        [SerializeField]
        private bool showPerformanceSummary = true;

        [Tooltip("Seconds available for the second tap confirming a destructive action.")]
        [SerializeField]
        private float destructiveConfirmationSeconds = 3f;

        public float DestructiveConfirmationSeconds => destructiveConfirmationSeconds;

        public bool StartOpen => startOpen;
        public RuntimeDebugCorner FpsCorner => fpsCorner;
        public int FpsFontSize => fpsFontSize;
        public Vector2 FpsOffset => fpsOffset;
        public float UiScale => uiScale;
        public float ReferenceShortEdge => referenceShortEdge;
        public float RefreshInterval => refreshInterval;
        public bool ShowPerformanceSummary => showPerformanceSummary;

        public void Validate()
        {
            if (float.IsNaN(destructiveConfirmationSeconds) ||
                float.IsInfinity(destructiveConfirmationSeconds) || destructiveConfirmationSeconds <= 0f)
            {
                throw new InvalidOperationException("Destructive confirmation duration must be finite and positive.");
            }

            if (!Enum.IsDefined(typeof(RuntimeDebugCorner), fpsCorner) ||
                fpsFontSize < 12 || fpsFontSize > 96 ||
                float.IsNaN(fpsOffset.x) || float.IsInfinity(fpsOffset.x) ||
                float.IsNaN(fpsOffset.y) || float.IsInfinity(fpsOffset.y) ||
                fpsOffset.x < 0f || fpsOffset.y < 0f)
            {
                throw new InvalidOperationException("FPS corner, font size or offset is invalid.");
            }
            if (float.IsNaN(referenceShortEdge) || float.IsInfinity(referenceShortEdge) ||
                referenceShortEdge < 360f || referenceShortEdge > 600f)
            {
                throw new InvalidOperationException("Debug reference short edge must be between 360 and 600.");
            }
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
