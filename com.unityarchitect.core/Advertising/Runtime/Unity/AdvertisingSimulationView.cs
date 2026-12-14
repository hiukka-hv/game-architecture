#if UNITY_EDITOR
using System;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UIElements;
using UnityArchitect.Systems.Advertising;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("UnityArchitect.Systems.Advertising.Tests")]

namespace UnityArchitect.Platforms.Unity.Advertising.Editor
{
    [DisallowMultipleComponent]
    public sealed class AdvertisingSimulationView : MonoBehaviour
    {
        private const float SimulatorSortingOrder = 1000f;
        private const float SafeMargin = 12f;
        private static readonly Vector2Int ReferenceResolution =
            new Vector2Int(1280, 720);

        [FormerlySerializedAs("formatLabel")]
        [SerializeField]
        private string previewLabel = "Advertisement";

        [SerializeField]
        private Color accentColor = new Color(0.18f, 0.55f, 0.95f, 1f);

        [SerializeField]
        private VisualTreeAsset viewTemplate;

        private AdvertisingPlacementDefinition _definition;
        private AdvertisingSimulationViewOptions _options;
        private Action _clicked;
        private Action<AdvertisingSimulationShowOutcome> _completed;
        private GameObject _uiHost;
        private PanelSettings _panelSettings;
        private ThemeStyleSheet _themeStyleSheet;
        private Font _runtimeFont;
        private UIDocument _document;
        private VisualElement _surface;
        private VisualElement _layoutRoot;
        private VisualElement _editorPreviewRoot;
        private Vector2Int _editorPreviewScreenSize;
        private Rect _editorPreviewSafeArea;
        private bool _fullScreen;
        private bool _useNativeViewportRect;
        private AdvertisingNativeOverlayRect _nativeViewportRect;
        private int _lastScreenWidth = -1;
        private int _lastScreenHeight = -1;
        private Rect _lastSafeArea;
        private float _lastPanelWidth = -1f;
        private float _lastPanelHeight = -1f;

        public void ConfigureDisplay(
            AdvertisingPlacementDefinition definition,
            AdvertisingSimulationViewOptions options,
            Action clicked)
        {
            _definition = definition
                ?? throw new ArgumentNullException(nameof(definition));
            _options = options
                ?? throw new ArgumentNullException(nameof(options));
            _clicked = clicked;
            _completed = null;
            _editorPreviewRoot = null;
            _fullScreen = false;
            _useNativeViewportRect = false;
            BuildInterface();
        }

        public void SetNativeOverlayLayout(AdvertisingNativeOverlayRect viewportRect)
        {
            if (_definition == null ||
                !string.Equals(
                    _definition.FormatKey,
                    "native",
                    StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    "Only a configured Native simulator view accepts a native overlay layout.");
            }

            _nativeViewportRect = viewportRect;
            _useNativeViewportRect = true;
            ApplyLayout();
        }

        public void SetDisplayVisible(bool visible)
        {
            if (_definition == null || _fullScreen)
            {
                throw new InvalidOperationException("Only a configured Display simulator view can change visibility.");
            }

            if (_layoutRoot == null)
            {
                throw new InvalidOperationException(
                    $"Advertising simulator prefab '{name}' has no initialized UI Toolkit root.");
            }

            _layoutRoot.style.display = visible
                ? DisplayStyle.Flex
                : DisplayStyle.None;

            if (visible)
            {
                ApplyLayout();
            }
        }

        public void ConfigureFullScreen(
            AdvertisingPlacementDefinition definition,
            Action clicked,
            Action<AdvertisingSimulationShowOutcome> completed)
        {
            _definition = definition
                ?? throw new ArgumentNullException(nameof(definition));
            _clicked = clicked;
            _completed = completed
                ?? throw new ArgumentNullException(nameof(completed));
            _options = null;
            _editorPreviewRoot = null;
            _fullScreen = true;
            _useNativeViewportRect = false;
            BuildInterface();
        }

        public void ConfigureEditorPreview(
            VisualElement root,
            Vector2Int screenSize,
            Rect safeArea,
            AdvertisingPlacementDefinition definition,
            AdvertisingSimulationViewOptions options,
            Action clicked,
            Action<AdvertisingSimulationShowOutcome> completed)
        {
            if (root == null)
            {
                throw new ArgumentNullException(nameof(root));
            }

            if (screenSize.x <= 0 || screenSize.y <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(screenSize));
            }

            if (safeArea.width <= 0f || safeArea.height <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(safeArea));
            }

            _definition = definition
                ?? throw new ArgumentNullException(nameof(definition));
            _editorPreviewRoot = root;
            _editorPreviewScreenSize = screenSize;
            _editorPreviewSafeArea = safeArea;
            _clicked = clicked;
            _completed = completed;
            _fullScreen = definition.IsFullScreen;
            _options = _fullScreen
                ? null
                : options ?? throw new ArgumentNullException(nameof(options));
            _useNativeViewportRect = false;

            if (_fullScreen && completed == null)
            {
                throw new ArgumentNullException(nameof(completed));
            }

            BuildInterface();
        }

        private void Update()
        {
            if (_surface == null || !ScreenLayoutChanged())
            {
                return;
            }

            ApplyLayout();
        }

        private void OnDestroy()
        {
            SetLayoutRoot(null);

            if (_panelSettings != null)
            {
                Destroy(_panelSettings);
                _panelSettings = null;
            }

            if (_themeStyleSheet != null)
            {
                Destroy(_themeStyleSheet);
                _themeStyleSheet = null;
            }

            _runtimeFont = null;
        }

        private void BuildInterface()
        {
            VisualElement root;

            if (_editorPreviewRoot != null)
            {
                root = _editorPreviewRoot;
            }
            else
            {
                EnsureDocument();
                root = _document.rootVisualElement;

                if (root == null)
                {
                    throw new InvalidOperationException(
                        $"Advertising simulator prefab '{name}' could not initialize its UI Toolkit document. Configure simulator views only while their GameObject is active in the hierarchy.");
                }
            }

            SetLayoutRoot(root);
            root.Clear();
            root.pickingMode = PickingMode.Ignore;
            EnsureRuntimeFont();
            root.style.unityFont = _runtimeFont;
            root.style.position = Position.Absolute;
            root.style.left = 0f;
            root.style.right = 0f;
            root.style.top = 0f;
            root.style.bottom = 0f;

            CloneAndBindTemplate(root);

            _lastScreenWidth = -1;
            _lastScreenHeight = -1;
            _lastPanelWidth = -1f;
            _lastPanelHeight = -1f;
            ApplyLayout();
        }

        private void SetLayoutRoot(VisualElement root)
        {
            if (_layoutRoot == root)
            {
                return;
            }

            _layoutRoot?.UnregisterCallback<GeometryChangedEvent>(HandleRootGeometryChanged);
            _layoutRoot = root;
            _layoutRoot?.RegisterCallback<GeometryChangedEvent>(HandleRootGeometryChanged);
        }

        private void HandleRootGeometryChanged(GeometryChangedEvent evt)
        {
            ApplyLayout();
        }

        private void EnsureDocument()
        {
            if (_document != null)
            {
                return;
            }

            _panelSettings = ScriptableObject.CreateInstance<PanelSettings>();
            _panelSettings.name = "Advertising Simulator Panel Settings";
            _panelSettings.hideFlags = HideFlags.DontSave;
            _panelSettings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            _panelSettings.referenceResolution = ReferenceResolution;
            _panelSettings.screenMatchMode =
                PanelScreenMatchMode.MatchWidthOrHeight;
            _panelSettings.match = 0.5f;
#if UNITY_6000_3_12_OR_NEWER
            _panelSettings.renderMode = PanelRenderMode.ScreenSpaceOverlay;
#endif
            _panelSettings.sortingOrder = SimulatorSortingOrder;

            _themeStyleSheet =
                ScriptableObject.CreateInstance<ThemeStyleSheet>();
            _themeStyleSheet.name = "Advertising Simulator Runtime Theme";
            _themeStyleSheet.hideFlags = HideFlags.DontSave;
            _panelSettings.themeStyleSheet = _themeStyleSheet;

            EnsureRuntimeFont();

            _uiHost = new GameObject("Advertising Simulator UI Toolkit");
            _uiHost.hideFlags = HideFlags.DontSave;
            _uiHost.transform.SetParent(transform, false);
            _uiHost.SetActive(false);
            _document = _uiHost.AddComponent<UIDocument>();
            _document.panelSettings = _panelSettings;
            _document.sortingOrder = SimulatorSortingOrder;
            _uiHost.SetActive(true);
        }

        private void EnsureRuntimeFont()
        {
            if (_runtimeFont != null)
            {
                return;
            }

            _runtimeFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            if (_runtimeFont == null)
            {
                throw new InvalidOperationException(
                    "Advertising simulator could not load Unity's built-in runtime font.");
            }
        }

        private void CloneAndBindTemplate(VisualElement root)
        {
            if (viewTemplate == null)
            {
                throw new InvalidOperationException(
                    $"Advertising simulator prefab '{name}' has no View Template. " +
                    "Assign the matching UXML asset or reimport the package.");
            }

            TemplateContainer template = viewTemplate.Instantiate();
            template.name = "simulated-ad-template";
            template.pickingMode = PickingMode.Ignore;
            template.style.position = Position.Absolute;
            template.style.left = 0f;
            template.style.right = 0f;
            template.style.top = 0f;
            template.style.bottom = 0f;
            root.Add(template);

            _surface = RequireElement<VisualElement>(template, "surface");
            _surface.pickingMode = PickingMode.Position;
            BindText(template);
            BindColors(template);
            BindButtons(template);
        }

        private void BindText(VisualElement template)
        {
            SetOptionalText(
                template,
                "format-label",
                _fullScreen
                    ? $"SIMULATED {PreviewLabel.ToUpperInvariant()}"
                    : $"Sponsored · {PreviewLabel}");

            string placementText;

            if (_fullScreen)
            {
                placementText =
                    $"Placement: {_definition.Id}\nProvider: simulation";
            }
            else if (IsMrec())
            {
                placementText =
                    $"Placement: {_definition.Id}  ·  Provider: simulation";
            }
            else
            {
                placementText = $"Sponsored · {_definition.Id}";
            }

            SetOptionalText(template, "placement-label", placementText);
        }

        private void BindColors(VisualElement template)
        {
            template.Query<VisualElement>(className: "dynamic-accent-background")
                .ForEach(element => element.style.backgroundColor = accentColor);
            template.Query<VisualElement>(className: "dynamic-accent-foreground")
                .ForEach(element => element.style.color = accentColor);
            template.Query<VisualElement>(className: "dynamic-accent-tint")
                .ForEach(element =>
                    element.style.backgroundColor = WithAlpha(accentColor, 0.14f));
            template.Query<VisualElement>(className: "dynamic-accent-border")
                .ForEach(element => SetBorder(
                    element,
                    WithAlpha(accentColor, _fullScreen ? 0.55f : 1f),
                    _fullScreen ? 1f : 2f));

            if (_fullScreen)
            {
                return;
            }

            Color background = _options.BackgroundColor;
            Color foreground = ReadableColor(background);
            _surface.style.backgroundColor = background;
            template.Query<VisualElement>(className: "dynamic-foreground")
                .ForEach(element => element.style.color = foreground);
            template.Query<VisualElement>(className: "dynamic-muted")
                .ForEach(element =>
                    element.style.color = WithAlpha(foreground, 0.72f));
        }

        private void BindButtons(VisualElement template)
        {
            RequireElement<Button>(template, "click-button").clicked +=
                () => _clicked?.Invoke();

            if (!_fullScreen)
            {
                return;
            }

            RequireElement<Button>(template, "close-button").clicked +=
                CompleteWithoutReward;
            RequireElement<Button>(template, "fail-button").clicked +=
                () => _completed?.Invoke(AdvertisingSimulationShowOutcome.Failed);

            if (_definition.GrantsReward)
            {
                RequireElement<Button>(template, "reward-button").clicked +=
                    () => _completed?.Invoke(AdvertisingSimulationShowOutcome.RewardEarned);
                RequireElement<Button>(
                    template,
                    "close-without-reward-button").clicked +=
                    CompleteWithoutReward;
            }
            else
            {
                RequireElement<Button>(template, "complete-button").clicked +=
                    CompleteWithoutReward;
            }
        }

        private T RequireElement<T>(VisualElement root, string elementName)
            where T : VisualElement
        {
            T element = root.Q<T>(elementName);

            if (element == null)
            {
                throw new InvalidOperationException(
                    $"Advertising View Template '{viewTemplate.name}' is missing " +
                    $"required {typeof(T).Name} '{elementName}'.");
            }

            return element;
        }

        private static void SetOptionalText(VisualElement root, string elementName, string value)
        {
            Label label = root.Q<Label>(elementName);

            if (label != null)
            {
                label.text = value;
            }
        }

        private void CompleteWithoutReward()
        {
            _completed?.Invoke(AdvertisingSimulationShowOutcome.Completed);
        }

        private void ApplyLayout()
        {
            if (_surface == null)
            {
                return;
            }

            VisualElement root = _layoutRoot;
            int screenWidth = CurrentScreenWidth;
            int screenHeight = CurrentScreenHeight;
            float panelWidth = ReadPanelDimension(root.resolvedStyle.width, screenWidth);
            float panelHeight = ReadPanelDimension(root.resolvedStyle.height, screenHeight);
            Rect safe = ConvertSafeAreaToPanel(panelWidth, panelHeight);

            if (_fullScreen)
            {
                ApplyFullScreenLayout(safe, panelWidth, panelHeight);
            }
            else
            {
                ApplyDisplayLayout(safe, panelWidth, panelHeight);
            }

            _lastScreenWidth = screenWidth;
            _lastScreenHeight = screenHeight;
            _lastSafeArea = CurrentSafeArea;
            _lastPanelWidth = panelWidth;
            _lastPanelHeight = panelHeight;
        }

        // A full-screen ad covers the whole panel like a real one; the safe area becomes padding
        // so its close button and content stay clear of notches, as the purchase simulator does.
        private void ApplyFullScreenLayout(Rect safe, float panelWidth, float panelHeight)
        {
            Vector4 padding = GetFullScreenPadding(safe, panelWidth, panelHeight);
            _surface.style.left = 0f;
            _surface.style.top = 0f;
            _surface.style.width = panelWidth;
            _surface.style.height = panelHeight;
            _surface.style.paddingLeft = padding.x;
            _surface.style.paddingTop = padding.y;
            _surface.style.paddingRight = padding.z;
            _surface.style.paddingBottom = padding.w;
        }

        // Returns left, top, right and bottom padding for a safe area given in panel units.
        internal static Vector4 GetFullScreenPadding(Rect safe, float panelWidth, float panelHeight)
        {
            return new Vector4(
                Mathf.Max(0f, safe.xMin),
                Mathf.Max(0f, safe.yMin),
                Mathf.Max(0f, panelWidth - safe.xMax),
                Mathf.Max(0f, panelHeight - safe.yMax));
        }

        private void ApplyDisplayLayout(Rect safe, float panelWidth, float panelHeight)
        {
            if (_useNativeViewportRect)
            {
                _surface.style.left =
                    _nativeViewportRect.X * panelWidth;
                _surface.style.top =
                    (1f - _nativeViewportRect.Y -
                     _nativeViewportRect.Height) * panelHeight;
                _surface.style.width =
                    _nativeViewportRect.Width * panelWidth;
                _surface.style.height =
                    _nativeViewportRect.Height * panelHeight;
                return;
            }

            float availableWidth = Mathf.Max(1f, safe.width - SafeMargin * 2f);
            float availableHeight = Mathf.Max(1f, safe.height - SafeMargin * 2f);
            float width = _options.AdaptiveWidth
                ? availableWidth
                : Mathf.Min(_options.ReferenceSize.x, availableWidth);
            float height = _options.AdaptiveWidth
                ? Mathf.Clamp(width / 6.4f, 72f, 104f)
                : Mathf.Min(_options.ReferenceSize.y, availableHeight);
            float left = safe.x + SafeMargin;
            float centerX = safe.x + (safe.width - width) * 0.5f;
            float right = safe.xMax - SafeMargin - width;
            float top = safe.y + SafeMargin;
            float centerY = safe.y + (safe.height - height) * 0.5f;
            float bottom = safe.y + safe.height - SafeMargin - height;
            float x;
            float y;

            switch (_options.Anchor)
            {
                case AdvertisingSimulationAnchor.TopLeft:
                    x = left;
                    y = top;
                    break;
                case AdvertisingSimulationAnchor.TopRight:
                    x = right;
                    y = top;
                    break;
                case AdvertisingSimulationAnchor.Center:
                    x = centerX;
                    y = centerY;
                    break;
                case AdvertisingSimulationAnchor.CenterLeft:
                    x = left;
                    y = centerY;
                    break;
                case AdvertisingSimulationAnchor.CenterRight:
                    x = right;
                    y = centerY;
                    break;
                case AdvertisingSimulationAnchor.BottomLeft:
                    x = left;
                    y = bottom;
                    break;
                case AdvertisingSimulationAnchor.BottomCenter:
                    x = centerX;
                    y = bottom;
                    break;
                case AdvertisingSimulationAnchor.BottomRight:
                    x = right;
                    y = bottom;
                    break;
                default:
                    x = centerX;
                    y = top;
                    break;
            }

            _surface.style.left = x;
            _surface.style.top = y;
            _surface.style.width = width;
            _surface.style.height = height;
        }

        private bool ScreenLayoutChanged()
        {
            VisualElement root = _layoutRoot;
            int screenWidth = CurrentScreenWidth;
            int screenHeight = CurrentScreenHeight;
            float panelWidth = root == null
                ? screenWidth
                : ReadPanelDimension(root.resolvedStyle.width, screenWidth);
            float panelHeight = root == null
                ? screenHeight
                : ReadPanelDimension(root.resolvedStyle.height, screenHeight);

            return _lastScreenWidth != screenWidth ||
                   _lastScreenHeight != screenHeight ||
                   _lastSafeArea != CurrentSafeArea ||
                   Mathf.Abs(_lastPanelWidth - panelWidth) > 0.5f ||
                   Mathf.Abs(_lastPanelHeight - panelHeight) > 0.5f;
        }

        private Rect ConvertSafeAreaToPanel(float panelWidth, float panelHeight)
        {
            Rect safe = CurrentSafeArea;
            int screenWidth = CurrentScreenWidth;
            int screenHeight = CurrentScreenHeight;
            float scaleX = panelWidth / Mathf.Max(1f, screenWidth);
            float scaleY = panelHeight / Mathf.Max(1f, screenHeight);
            return new Rect(
                safe.x * scaleX,
                (screenHeight - safe.yMax) * scaleY,
                safe.width * scaleX,
                safe.height * scaleY);
        }

        private string PreviewLabel => string.IsNullOrWhiteSpace(previewLabel)
            ? "Advertisement"
            : previewLabel.Trim();

        private int CurrentScreenWidth => _editorPreviewRoot == null
            ? Screen.width
            : _editorPreviewScreenSize.x;

        private int CurrentScreenHeight => _editorPreviewRoot == null
            ? Screen.height
            : _editorPreviewScreenSize.y;

        private Rect CurrentSafeArea => _editorPreviewRoot == null
            ? Screen.safeArea
            : _editorPreviewSafeArea;

        private bool IsMrec()
        {
            return _options.ReferenceSize.y > 120f ||
                   string.Equals(_definition.FormatKey, "mrec", StringComparison.OrdinalIgnoreCase);
        }

        private static float ReadPanelDimension(float resolved, float fallback)
        {
            return float.IsNaN(resolved) || resolved <= 0f
                ? fallback
                : resolved;
        }

        private static Color ReadableColor(Color background)
        {
            float luminance =
                background.r * 0.2126f +
                background.g * 0.7152f +
                background.b * 0.0722f;
            return luminance > 0.58f
                ? new Color(0.04f, 0.055f, 0.08f, 1f)
                : Color.white;
        }

        private static Color WithAlpha(Color color, float alpha)
        {
            color.a = alpha;
            return color;
        }

        private static void SetBorder(VisualElement element, Color color, float width)
        {
            element.style.borderTopColor = color;
            element.style.borderRightColor = color;
            element.style.borderBottomColor = color;
            element.style.borderLeftColor = color;
            element.style.borderTopWidth = width;
            element.style.borderRightWidth = width;
            element.style.borderBottomWidth = width;
            element.style.borderLeftWidth = width;
        }
    }
}
#endif
