using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace UnityArchitect.Platforms.Unity.Diagnostics
{
    // Owns the UI Toolkit document. UI Toolkit receives Input System touches on device;
    // the IMGUI panel this replaced did not.
    public sealed partial class UnityRuntimeDebugHost
    {
        // Above the advertising and purchase simulators, which use 1000.
        private const float ViewSortingOrder = 30000f;
        private const float SmallestScreenShortEdge = 360f;

        private DiagnosticsPanelView _view;
        private GameObject _viewHost;
        private PanelSettings _panelSettings;
        private ThemeStyleSheet _theme;
        private bool _viewFailed;

        internal DiagnosticsUiConfig Config => _config;

        // Same scale the IMGUI panel used: the short edge against the configured reference.
        internal static float CalculateScale(Rect safeArea, float referenceShortEdge, float uiScale)
        {
            float shortEdge = Mathf.Min(safeArea.width, safeArea.height);
            if (shortEdge <= 0f)
            {
                return 1f;
            }

            float preferred = shortEdge / referenceShortEdge * uiScale;
            return Mathf.Min(Mathf.Clamp(preferred, 0.75f, 6f), shortEdge / SmallestScreenShortEdge);
        }

        internal bool ConsumeViewDirty()
        {
            bool dirty = _viewDirty;
            _viewDirty = false;
            return dirty;
        }

        private void EnsureView()
        {
            if (_view != null || _viewFailed)
            {
                return;
            }

            try
            {
                if (!_config.HasViews)
                {
                    throw new InvalidOperationException(
                        "Diagnostics UI config needs its panel, row and item templates.");
                }

                _panelSettings = ScriptableObject.CreateInstance<PanelSettings>();
                _panelSettings.name = "Diagnostics Panel Settings";
                _panelSettings.hideFlags = HideFlags.DontSave;
                _panelSettings.scaleMode = PanelScaleMode.ConstantPixelSize;
                _panelSettings.scale = CalculateScale(Screen.safeArea, _config.ReferenceShortEdge, _config.UiScale);
                _panelSettings.sortingOrder = ViewSortingOrder;
                // Every control is styled by DiagnosticsPanel.uss, as the advertising simulator does.
                _theme = ScriptableObject.CreateInstance<ThemeStyleSheet>();
                _theme.name = "Diagnostics Runtime Theme";
                _theme.hideFlags = HideFlags.DontSave;
                _panelSettings.themeStyleSheet = _theme;

                _viewHost = new GameObject("Diagnostics UI");
                _viewHost.hideFlags = HideFlags.DontSave;
                _viewHost.transform.SetParent(transform, false);
                _viewHost.SetActive(false);
                UIDocument document = _viewHost.AddComponent<UIDocument>();
                document.panelSettings = _panelSettings;
                document.sortingOrder = ViewSortingOrder;
                _viewHost.SetActive(true);

                VisualElement root = document.rootVisualElement;
                root.pickingMode = PickingMode.Ignore;
                root.style.unityFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                _config.PanelTemplate.CloneTree(root);
                _view = new DiagnosticsPanelView(root, this);
                _viewDirty = true;
            }
            catch (Exception exception)
            {
                _viewFailed = true;
                ReleaseView();
                ReportException(exception);
            }
        }

        private void SyncView(bool valuesRefreshed)
        {
            if (_view == null)
            {
                return;
            }

            float scale = CalculateScale(Screen.safeArea, _config.ReferenceShortEdge, _config.UiScale);
            if (!Mathf.Approximately(_panelSettings.scale, scale))
            {
                _panelSettings.scale = scale;
            }

            _view.Sync(valuesRefreshed);
        }

        private void HideView()
        {
            if (_viewHost != null)
            {
                _viewHost.SetActive(false);
            }
        }

        private void ReleaseView()
        {
            _view = null;
            DestroyOwned(_viewHost);
            DestroyOwned(_panelSettings);
            DestroyOwned(_theme);
            _viewHost = null;
            _panelSettings = null;
            _theme = null;
        }

        private static void DestroyOwned(UnityEngine.Object target)
        {
            if (target == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Destroy(target);
            }
            else
            {
                DestroyImmediate(target);
            }
        }
    }
}
