using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace UnityArchitect.Platforms.Unity.Diagnostics
{
    [CreateAssetMenu(
        fileName = "DiagnosticsUiConfig",
        menuName = "Unity Architect/Diagnostics/UI Config")]
    public sealed class DiagnosticsUiConfig : ScriptableObject
    {
        public const int MinimumFpsFontSize = 12;
        public const int MaximumFpsFontSize = 96;
        public const float MinimumUiScale = 0.75f;
        public const float MaximumUiScale = 2f;
        public const float MinimumReferenceShortEdge = 360f;
        public const float MaximumReferenceShortEdge = 600f;
        public const float MinimumRefreshInterval = 0.1f;
        public const float MaximumRefreshInterval = 2f;

        [SerializeField]
        private bool startOpen;

        [SerializeField]
        private RuntimeDebugCorner fpsCorner = RuntimeDebugCorner.TopRight;

        [SerializeField]
        [Range(MinimumFpsFontSize, MaximumFpsFontSize)]
        private int fpsFontSize = 28;

        [SerializeField]
        private Vector2 fpsOffset = new Vector2(16f, 16f);

        [Range(MinimumUiScale, MaximumUiScale)]
        [SerializeField]
        private float uiScale = 1f;

        [SerializeField]
        [Range(MinimumReferenceShortEdge, MaximumReferenceShortEdge)]
        private float referenceShortEdge = 420f;

        [Range(MinimumRefreshInterval, MaximumRefreshInterval)]
        [SerializeField]
        private float refreshInterval = 0.25f;

        [SerializeField]
        private bool showPerformanceSummary = true;

        [Tooltip("Seconds available for the second tap confirming a destructive action.")]
        [SerializeField]
        private float destructiveConfirmationSeconds = 3f;

        [Header("Views")]
        [Tooltip("Panel layout: launcher, navigation, page body and choice picker.")]
        [SerializeField]
        private VisualTreeAsset panelTemplate;

        [Tooltip("One row per debug control; the row's modifier class shows the parts it needs.")]
        [SerializeField]
        private VisualTreeAsset rowTemplate;

        [Tooltip("A list button used for groups, pages, choice options and action rows.")]
        [SerializeField]
        private VisualTreeAsset itemTemplate;

        [Tooltip("Runtime theme with Unity's default control styles; without it scroll views and text fields lose "
            + "their layout. Views/DiagnosticsRuntimeTheme.tss imports the default theme.")]
        [SerializeField]
        private ThemeStyleSheet theme;

        public ThemeStyleSheet Theme => theme;
        public float DestructiveConfirmationSeconds => destructiveConfirmationSeconds;
        public VisualTreeAsset PanelTemplate => panelTemplate;
        public VisualTreeAsset RowTemplate => rowTemplate;
        public VisualTreeAsset ItemTemplate => itemTemplate;
        public bool HasViews =>
            panelTemplate != null && rowTemplate != null && itemTemplate != null && theme != null;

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
            if (!IsFinite(destructiveConfirmationSeconds) || destructiveConfirmationSeconds <= 0f)
            {
                throw new InvalidOperationException("Destructive confirmation duration must be finite and positive.");
            }

            if (!Enum.IsDefined(typeof(RuntimeDebugCorner), fpsCorner) ||
                fpsFontSize < MinimumFpsFontSize || fpsFontSize > MaximumFpsFontSize ||
                !IsFinite(fpsOffset.x) || !IsFinite(fpsOffset.y) ||
                fpsOffset.x < 0f || fpsOffset.y < 0f)
            {
                throw new InvalidOperationException("FPS corner, font size or offset is invalid.");
            }

            if (!IsInRange(referenceShortEdge, MinimumReferenceShortEdge, MaximumReferenceShortEdge))
            {
                throw new InvalidOperationException(
                    $"Debug reference short edge must be between {MinimumReferenceShortEdge} and " +
                    $"{MaximumReferenceShortEdge}.");
            }

            if (!IsInRange(uiScale, MinimumUiScale, MaximumUiScale))
            {
                throw new InvalidOperationException(
                    $"Runtime debug UI scale must be between {MinimumUiScale} and {MaximumUiScale}.");
            }

            if (!IsInRange(refreshInterval, MinimumRefreshInterval, MaximumRefreshInterval))
            {
                throw new InvalidOperationException(
                    $"Runtime debug refresh interval must be between {MinimumRefreshInterval} and " +
                    $"{MaximumRefreshInterval} seconds.");
            }
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private static bool IsInRange(float value, float minimum, float maximum)
        {
            return IsFinite(value) && value >= minimum && value <= maximum;
        }
    }
}
