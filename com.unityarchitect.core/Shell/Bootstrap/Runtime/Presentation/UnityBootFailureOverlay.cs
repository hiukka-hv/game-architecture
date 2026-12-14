using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game.Bootstrap
{
    /// <summary>Attaches the startup failure overlay to the application host with its authored view.</summary>
    internal sealed class UnityBootFailureView
    {
        private readonly VisualTreeAsset _template;

        public UnityBootFailureView(VisualTreeAsset template)
        {
            _template = template != null ? template : throw new ArgumentNullException(nameof(template));
        }

        public UnityBootFailureOverlay Attach(GameObject host)
        {
            if (host == null)
            {
                throw new ArgumentNullException(nameof(host));
            }

            UnityBootFailureOverlay overlay = host.GetComponent<UnityBootFailureOverlay>();
            if (overlay == null)
            {
                overlay = host.AddComponent<UnityBootFailureOverlay>();
            }

            overlay.Configure(_template);
            return overlay;
        }
    }

    /// <summary>
    /// Full-screen startup error drawn with UI Toolkit, which receives Input System touches on device. The IMGUI window it
    /// replaced received no input with the Input System only, so its buttons could not be tapped on phones.
    /// </summary>
    [DisallowMultipleComponent]
    internal sealed class UnityBootFailureOverlay : MonoBehaviour
    {
        private const string DefaultTitle = "Startup Error";
        // Below the debug panel (30000) so diagnostics stay usable after a failed start.
        private const float SortingOrder = 20000f;
        private static readonly Vector2 ReferenceResolution = new Vector2(1080f, 1920f);

        private VisualTreeAsset _template;
        private GameObject _viewHost;
        private UIDocument _document;
        private PanelSettings _panelSettings;
        private ThemeStyleSheet _theme;
        private string _title = DefaultTitle;
        private string _message;
        private Action _retry;
        private bool _visible;

        internal bool IsVisible => _visible;
        internal string Title => _title;
        internal string Message => _message;
        internal bool CanRetry => _retry != null;
        internal VisualElement Root => _visible && _document != null ? _document.rootVisualElement : null;

        public void Configure(VisualTreeAsset template)
        {
            _template = template != null ? template : throw new ArgumentNullException(nameof(template));
        }

        public void ShowRecoverable(string title, string message, Action retry)
        {
            _retry = retry ?? throw new ArgumentNullException(nameof(retry));
            Present(string.IsNullOrWhiteSpace(title) ? DefaultTitle : title, message);
        }

        public void Show(string message)
        {
            _retry = null;
            Present(DefaultTitle, message);
        }

        public void Hide()
        {
            _visible = false;
            _retry = null;
            enabled = false;
            if (_viewHost != null)
            {
                _viewHost.SetActive(false);
            }
        }

        internal void Retry()
        {
            Action retry = _retry;
            if (retry == null)
            {
                return;
            }

            Hide();
            retry();
        }

        private void Awake()
        {
            enabled = false;
        }

        private void OnDestroy()
        {
            DestroyOwned(_viewHost);
            DestroyOwned(_panelSettings);
            DestroyOwned(_theme);
        }

        private void Present(string title, string message)
        {
            if (_template == null)
            {
                throw new InvalidOperationException("The boot failure overlay has no view template.");
            }

            _title = title;
            _message = string.IsNullOrWhiteSpace(message) ? "Unable to start the game." : message;
            _visible = true;
            enabled = true;
            EnsureDocument();
            // UIDocument clones its template again on every activation, so bind after activating.
            _viewHost.SetActive(true);
            Bind(_document.rootVisualElement);
        }

        private void EnsureDocument()
        {
            if (_document != null)
            {
                return;
            }

            _panelSettings = ScriptableObject.CreateInstance<PanelSettings>();
            _panelSettings.name = "Boot Failure Panel Settings";
            _panelSettings.hideFlags = HideFlags.DontSave;
            _panelSettings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            _panelSettings.referenceResolution = Vector2Int.RoundToInt(ReferenceResolution);
            _panelSettings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            _panelSettings.match = 0.5f;
            _panelSettings.sortingOrder = SortingOrder;
            // BootFailureOverlay.uss styles every element, as the debug panel and ad simulator do.
            _theme = ScriptableObject.CreateInstance<ThemeStyleSheet>();
            _theme.hideFlags = HideFlags.DontSave;
            _panelSettings.themeStyleSheet = _theme;

            _viewHost = new GameObject("Boot Failure UI");
            _viewHost.hideFlags = HideFlags.DontSave;
            _viewHost.transform.SetParent(transform, false);
            _viewHost.SetActive(false);
            _document = _viewHost.AddComponent<UIDocument>();
            _document.panelSettings = _panelSettings;
            _document.sortingOrder = SortingOrder;
            _document.visualTreeAsset = _template;
        }

        private void Bind(VisualElement root)
        {
            // The document root does not stretch on its own: at zero height the centered window rises off screen.
            root.style.flexGrow = 1f;
            root.style.unityFontDefinition =
                FontDefinition.FromFont(Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
            Require<Label>(root, "title").text = _title;
            Require<Label>(root, "message").text = _message;
            Button retry = Require<Button>(root, "retry-button");
            retry.style.display = _retry != null ? DisplayStyle.Flex : DisplayStyle.None;
            retry.clicked += Retry;
            Require<Button>(root, "quit-button").clicked += UnityEngine.Application.Quit;

            VisualElement backdrop = Require<VisualElement>(root, "backdrop");
            root.RegisterCallback<GeometryChangedEvent>(_ => ApplySafeArea(root, backdrop));
        }

        // The backdrop covers the whole screen; the safe area becomes padding around the window.
        private static void ApplySafeArea(VisualElement root, VisualElement backdrop)
        {
            Vector2 panel = root.layout.size;
            if (float.IsNaN(panel.x) || panel.x <= 0f || Screen.width <= 0 || Screen.height <= 0)
            {
                return;
            }

            Rect safe = Screen.safeArea;
            float scaleX = panel.x / Screen.width;
            float scaleY = panel.y / Screen.height;
            backdrop.style.paddingLeft = Mathf.Max(0f, safe.xMin) * scaleX;
            backdrop.style.paddingRight = Mathf.Max(0f, Screen.width - safe.xMax) * scaleX;
            backdrop.style.paddingTop = Mathf.Max(0f, Screen.height - safe.yMax) * scaleY;
            backdrop.style.paddingBottom = Mathf.Max(0f, safe.yMin) * scaleY;
        }

        private static T Require<T>(VisualElement root, string name) where T : VisualElement
        {
            return root.Q<T>(name) ??
                throw new InvalidOperationException($"Boot failure overlay template has no '{name}' element.");
        }

        private static void DestroyOwned(UnityEngine.Object target)
        {
            if (target == null)
            {
                return;
            }

            if (UnityEngine.Application.isPlaying)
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
