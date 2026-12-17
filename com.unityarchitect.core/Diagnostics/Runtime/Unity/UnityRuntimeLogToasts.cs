using System;
using UnityArchitect.Core.Diagnostics;
using UnityEngine;
using UnityEngine.UIElements;

namespace UnityArchitect.Platforms.Unity.Diagnostics
{
    /// <summary>
    /// Shows Unity log messages as short toasts in the top-left of the safe area, on its own UI Toolkit panel above
    /// the game. It never uses the game's in-app notifications, so game toasts keep their slots. Captures logs from
    /// any thread through <see cref="RuntimeLogToastQueue"/> and renders on the main thread; touches pass through.
    /// While <see cref="DebugOverlay.Logs"/> is hidden it shows nothing and drops new messages, so none burst in
    /// when it shows again; the Diagnostics Logs page still records them.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UnityRuntimeLogToasts : MonoBehaviour
    {
        private const int SortingOrder = 32000;
        private const float DurationSeconds = 4f;
        private const float ReferenceShortEdge = 1080f;
        private const float FontSize = 26f;
        internal const string ThemeResource = "UnityArchitect/LogToastsTheme";

        [ThreadStatic]
        private static bool _isRendering;

        private RuntimeLogToastQueue _queue;
        private PanelSettings _panelSettings;
        private GameObject _viewHost;
        private VisualElement _list;
        private Rect _appliedSafeArea;
        private DebugOverlaySettings _overlays;

        public void Configure(DebugSeverity minimumLevel, DebugOverlaySettings overlays = null)
        {
            if (_queue != null)
            {
                return;
            }

            _overlays = overlays;
            _queue = new RuntimeLogToastQueue(minimumLevel, DurationSeconds);
            Application.logMessageReceivedThreaded += Receive;
        }

        private void OnDestroy()
        {
            Application.logMessageReceivedThreaded -= Receive;
            if (_viewHost != null)
            {
                Destroy(_viewHost);
            }

            if (_panelSettings != null)
            {
                Destroy(_panelSettings);
            }
        }

        private bool IsShown => _overlays == null || _overlays.IsShown(DebugOverlay.Logs);

        private void Receive(string message, string stackTrace, LogType type)
        {
            if (!_isRendering && IsShown)
            {
                _queue?.Add(type, message);
            }
        }

        private void Update()
        {
            if (_queue == null)
            {
                return;
            }

            bool shown = IsShown;
            DisplayStyle display = shown ? DisplayStyle.Flex : DisplayStyle.None;
            if (_list != null && _list.style.display != display)
            {
                _list.style.display = display;
            }

            _isRendering = true;
            try
            {
                bool changed = _queue.Tick(Time.unscaledTime);
                if (!shown)
                {
                    return;
                }

                if (changed || _list != null && Screen.safeArea != _appliedSafeArea)
                {
                    Render();
                }
            }
            finally
            {
                _isRendering = false;
            }
        }

        private void Render()
        {
            if (_list == null && _queue.Visible.Count == 0)
            {
                return;
            }

            EnsureView();
            ApplySafeArea();
            _list.Clear();
            foreach (RuntimeLogToast toast in _queue.Visible)
            {
                _list.Add(CreateRow(toast));
            }
        }

        private void EnsureView()
        {
            if (_list != null)
            {
                return;
            }

            _panelSettings = ScriptableObject.CreateInstance<PanelSettings>();
            _panelSettings.name = "Log Toasts Panel Settings";
            _panelSettings.hideFlags = HideFlags.DontSave;
            _panelSettings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            _panelSettings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            _panelSettings.referenceResolution = new Vector2Int((int)ReferenceShortEdge, (int)ReferenceShortEdge);
            _panelSettings.match = Screen.width < Screen.height ? 0f : 1f;
            _panelSettings.sortingOrder = SortingOrder;
            // A panel without a theme draws nothing in players; the default runtime theme is enough here.
            _panelSettings.themeStyleSheet = Resources.Load<ThemeStyleSheet>(ThemeResource);

            _viewHost = new GameObject("Log Toasts");
            _viewHost.hideFlags = HideFlags.DontSave;
            _viewHost.transform.SetParent(transform, false);
            UIDocument document = _viewHost.AddComponent<UIDocument>();
            document.panelSettings = _panelSettings;
            document.sortingOrder = SortingOrder;

            VisualElement root = document.rootVisualElement;
            root.pickingMode = PickingMode.Ignore;
            root.style.unityFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _list = new VisualElement { pickingMode = PickingMode.Ignore };
            _list.style.position = Position.Absolute;
            _list.style.maxWidth = Length.Percent(70f);
            root.Add(_list);
        }

        // Safe-area insets are in screen pixels; the panel scales them to its own units once it has a layout.
        private void ApplySafeArea()
        {
            Rect safeArea = Screen.safeArea;
            _panelSettings.match = Screen.width < Screen.height ? 0f : 1f;
            float panelHeight = _list.parent.layout.height;
            bool hasLayout = panelHeight > 0f && Screen.height > 0;
            float scale = hasLayout ? panelHeight / Screen.height : 1f;
            _appliedSafeArea = hasLayout ? safeArea : Rect.zero;
            _list.style.left = safeArea.xMin * scale + 16f;
            _list.style.top = (Screen.height - safeArea.yMax) * scale + 16f;
        }

        private static VisualElement CreateRow(RuntimeLogToast toast)
        {
            Label row = new Label(toast.Text) { pickingMode = PickingMode.Ignore };
            row.style.fontSize = FontSize;
            row.style.color = Color.white;
            row.style.whiteSpace = WhiteSpace.Normal;
            row.style.backgroundColor = BackgroundFor(toast.Severity);
            row.style.marginBottom = 8f;
            row.style.paddingLeft = 16f;
            row.style.paddingRight = 16f;
            row.style.paddingTop = 8f;
            row.style.paddingBottom = 8f;
            row.style.borderTopLeftRadius = 12f;
            row.style.borderTopRightRadius = 12f;
            row.style.borderBottomLeftRadius = 12f;
            row.style.borderBottomRightRadius = 12f;
            return row;
        }

        private static Color BackgroundFor(DebugSeverity severity)
        {
            return severity == DebugSeverity.Error ? new Color(0.72f, 0.16f, 0.16f, 0.92f) :
                severity == DebugSeverity.Warning ? new Color(0.70f, 0.48f, 0.05f, 0.92f) :
                new Color(0.12f, 0.36f, 0.62f, 0.92f);
        }
    }
}
