using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.UIElements;
using UnityArchitect.Systems.IAP;

namespace UnityArchitect.Platforms.Unity.IAP.Editor
{
    public sealed class IAPPurchaseSimulationView : IDisposable
    {
        private const float SimulatorSortingOrder = 1100f;
        private const float BaseSafeAreaPadding = 16f;

        private static readonly Vector2Int ReferenceResolution =
            new Vector2Int(1280, 720);

        private Action _cancelled;
        private Action _confirmed;
        private PanelSettings _panelSettings;
        private ThemeStyleSheet _themeStyleSheet;
        private Font _runtimeFont;
        private GameObject _uiHost;
        private UIDocument _document;
        private VisualElement _surface;
        private VisualElement _rootElement;
        private Button _closeButton;
        private Button _cancelButton;
        private Button _buyButton;
        private Label _buyButtonLabel;
        private bool _decisionSubmitted;

        public IAPPurchaseSimulationView(
            GameObject host,
            VisualTreeAsset viewTemplate,
            IAPProductSnapshot product,
            Action cancelled,
            Action confirmed)
        {
            if (host == null)
            {
                throw new ArgumentNullException(nameof(host));
            }

            if (viewTemplate == null)
            {
                throw new ArgumentNullException(nameof(viewTemplate));
            }

            if (product == null)
            {
                throw new ArgumentNullException(nameof(product));
            }

            _cancelled = cancelled
                ?? throw new ArgumentNullException(nameof(cancelled));
            _confirmed = confirmed
                ?? throw new ArgumentNullException(nameof(confirmed));

            try
            {
                BuildInterface(host, viewTemplate, product);
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        public void Dispose()
        {
            if (_surface != null)
            {
                _surface.UnregisterCallback<KeyDownEvent>(HandleKeyDown);
                _surface = null;
            }

            if (_rootElement != null)
            {
                _rootElement.UnregisterCallback<GeometryChangedEvent>(
                    HandleGeometryChanged);
                _rootElement = null;
            }

            if (_closeButton != null)
            {
                _closeButton.clicked -= NotifyCancelled;
                _closeButton = null;
            }

            if (_cancelButton != null)
            {
                _cancelButton.clicked -= NotifyCancelled;
                _cancelButton = null;
            }

            if (_buyButton != null)
            {
                _buyButton.clicked -= NotifyConfirmed;
                _buyButton = null;
            }

            _buyButtonLabel = null;
            _decisionSubmitted = false;

            _cancelled = null;
            _confirmed = null;

            if (_document != null)
            {
                _document.panelSettings = null;
                _document.visualTreeAsset = null;
                _document = null;
            }

            if (_uiHost != null)
            {
                DestroyOwnedObject(_uiHost);
                _uiHost = null;
            }

            if (_panelSettings != null)
            {
                DestroyOwnedObject(_panelSettings);
                _panelSettings = null;
            }

            if (_themeStyleSheet != null)
            {
                DestroyOwnedObject(_themeStyleSheet);
                _themeStyleSheet = null;
            }

            _runtimeFont = null;
        }

        private void BuildInterface(
            GameObject host,
            VisualTreeAsset viewTemplate,
            IAPProductSnapshot product)
        {
            EnsureDocument(host, viewTemplate);
            VisualElement root = _document.rootVisualElement
                ?? throw new InvalidOperationException(
                    "IAP simulator could not initialize its UI root.");
            _rootElement = root;
            root.pickingMode = PickingMode.Ignore;
            root.style.unityFont = _runtimeFont;
            root.style.position = Position.Absolute;
            root.style.left = 0f;
            root.style.right = 0f;
            root.style.top = 0f;
            root.style.bottom = 0f;

            _surface = RequireElement<VisualElement>(root, "surface");
            _surface.pickingMode = PickingMode.Position;
            BindProduct(root, product);
            BindActions(root);
            _surface.focusable = true;
            _surface.RegisterCallback<KeyDownEvent>(HandleKeyDown);
            root.RegisterCallback<GeometryChangedEvent>(
                HandleGeometryChanged);
            ApplySafeArea(root);
            _surface.Focus();
        }

        private void EnsureDocument(
            GameObject host,
            VisualTreeAsset viewTemplate)
        {
            if (_document != null)
            {
                return;
            }

            _panelSettings = ScriptableObject.CreateInstance<PanelSettings>();
            _panelSettings.name = "IAP Simulator Panel Settings";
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
            _themeStyleSheet.name = "IAP Simulator Runtime Theme";
            _themeStyleSheet.hideFlags = HideFlags.DontSave;
            _panelSettings.themeStyleSheet = _themeStyleSheet;

            _runtimeFont = Resources.GetBuiltinResource<Font>(
                "LegacyRuntime.ttf");

            if (_runtimeFont == null)
            {
                throw new InvalidOperationException(
                    "IAP simulator could not load the built-in font.");
            }

            _uiHost = new GameObject("IAP Simulator UI Toolkit");
            _uiHost.hideFlags = HideFlags.DontSave;
            _uiHost.transform.SetParent(host.transform, false);
            _uiHost.SetActive(false);
            _document = _uiHost.AddComponent<UIDocument>();
            _document.panelSettings = _panelSettings;
            _document.sortingOrder = SimulatorSortingOrder;
            _document.visualTreeAsset = viewTemplate;
            _uiHost.SetActive(true);
        }

        private static void BindProduct(
            VisualElement template,
            IAPProductSnapshot product)
        {
            string title = string.IsNullOrWhiteSpace(product.Title)
                ? product.Id
                : product.Title.Trim();
            string description = string.IsNullOrWhiteSpace(
                    product.Description)
                ? "Unlock this item in the current game."
                : product.Description.Trim();
            string price = ResolvePrice(product);

            RequireElement<Label>(template, "product-title").text = title;
            RequireElement<Label>(template, "product-description").text =
                description;
            RequireElement<Label>(template, "product-id").text = product.Id;
            RequireElement<Label>(template, "purchase-type").text =
                ResolvePurchaseType(product.Type);
            RequireElement<Label>(template, "product-price").text = price;
            Label buyLabel = RequireElement<Label>(
                template,
                "buy-button-label");
            buyLabel.text = "BUY  •  " + price;
            buyLabel.pickingMode = PickingMode.Ignore;
            RequireElement<Label>(template, "cancel-button-label")
                .pickingMode = PickingMode.Ignore;
            RequireElement<Label>(template, "close-button-label")
                .pickingMode = PickingMode.Ignore;
        }

        private void BindActions(VisualElement template)
        {
            _closeButton = RequireElement<Button>(template, "close-button");
            _cancelButton = RequireElement<Button>(template, "cancel-button");
            _buyButton = RequireElement<Button>(template, "buy-button");
            _buyButtonLabel = RequireElement<Label>(
                template,
                "buy-button-label");
            _closeButton.clicked += NotifyCancelled;
            _cancelButton.clicked += NotifyCancelled;
            _buyButton.clicked += NotifyConfirmed;
        }

        private void HandleKeyDown(KeyDownEvent evt)
        {
            if (evt.keyCode != KeyCode.Escape)
            {
                return;
            }

            evt.StopPropagation();
            NotifyCancelled();
        }

        private void NotifyCancelled()
        {
            if (_decisionSubmitted)
            {
                return;
            }

            _decisionSubmitted = true;
            _cancelled?.Invoke();
        }

        private void NotifyConfirmed()
        {
            if (_decisionSubmitted)
            {
                return;
            }

            _decisionSubmitted = true;
            _closeButton.SetEnabled(false);
            _cancelButton.SetEnabled(false);
            _buyButton.SetEnabled(false);
            _buyButtonLabel.text = "PROCESSING...";
            _confirmed?.Invoke();
        }

        private void HandleGeometryChanged(GeometryChangedEvent evt)
        {
            ApplySafeArea(_rootElement);
        }

        private void ApplySafeArea(VisualElement root)
        {
            if (root == null ||
                Screen.width <= 0 ||
                Screen.height <= 0 ||
                float.IsNaN(root.resolvedStyle.width) ||
                float.IsNaN(root.resolvedStyle.height))
            {
                return;
            }

            Rect safeArea = Screen.safeArea;
            float scaleX = root.resolvedStyle.width / Screen.width;
            float scaleY = root.resolvedStyle.height / Screen.height;
            _surface.style.paddingLeft = BaseSafeAreaPadding +
                safeArea.xMin * scaleX;
            _surface.style.paddingRight = BaseSafeAreaPadding +
                (Screen.width - safeArea.xMax) * scaleX;
            _surface.style.paddingTop = BaseSafeAreaPadding +
                (Screen.height - safeArea.yMax) * scaleY;
            _surface.style.paddingBottom = BaseSafeAreaPadding +
                safeArea.yMin * scaleY;
        }

        private static string ResolvePrice(IAPProductSnapshot product)
        {
            if (!string.IsNullOrWhiteSpace(product.LocalizedPrice))
            {
                return product.LocalizedPrice.Trim();
            }

            string amount = product.Price.ToString(
                "0.##",
                CultureInfo.InvariantCulture);
            return string.IsNullOrWhiteSpace(product.CurrencyCode)
                ? amount
                : product.CurrencyCode.Trim().ToUpperInvariant() + " " +
                  amount;
        }

        private static string ResolvePurchaseType(IAPProductType type)
        {
            switch (type)
            {
                case IAPProductType.NonConsumable:
                    return "One-time purchase";
                case IAPProductType.Subscription:
                    return "Subscription";
                default:
                    return "Consumable purchase";
            }
        }

        private static T RequireElement<T>(
            VisualElement root,
            string elementName)
            where T : VisualElement
        {
            T element = root.Q<T>(elementName);
            return element
                ?? throw new InvalidOperationException(
                    $"IAP simulator template is missing {typeof(T).Name} " +
                    $"'{elementName}'.");
        }

        private static void DestroyOwnedObject(UnityEngine.Object value)
        {
            if (value == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                UnityEngine.Object.Destroy(value);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(value);
            }
        }
    }
}
