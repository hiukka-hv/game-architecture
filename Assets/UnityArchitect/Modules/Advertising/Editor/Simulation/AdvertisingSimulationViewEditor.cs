using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using UnityArchitect.Platforms.Unity.EditorUi;
using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising.Editor
{
    [CustomEditor(typeof(AdvertisingSimulationView))]
    internal sealed class AdvertisingSimulationViewEditor : UnityEditor.Editor
    {
        private static readonly Dictionary<string, AdvertisingFormatAttribute>
            FormatMetadata = BuildFormatMetadata();

        private SerializedProperty _previewLabel;
        private SerializedProperty _accentColor;
        private SerializedProperty _viewTemplate;

        private void OnEnable()
        {
            _previewLabel = serializedObject.FindProperty("previewLabel");
            _accentColor = serializedObject.FindProperty("accentColor");
            _viewTemplate = serializedObject.FindProperty("viewTemplate");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            var view = (AdvertisingSimulationView)target;
            bool resolved = TryResolveFormat(view, out string formatKey);
            bool formatDeclared = resolved &&
                                  TryGetFormatMetadata(
                                      formatKey,
                                      out _);

            using (new EditorGUI.DisabledScope(true))
            {
                EditorGUILayout.TextField(
                    "Format Key",
                    resolved ? formatKey : "Unknown");
            }

            EditorGUILayout.PropertyField(_previewLabel, new GUIContent(
                "Preview Label",
                "Cosmetic text shown by the Editor simulator. It does not change the Format Key or provider routing."));
            EditorGUILayout.PropertyField(_accentColor);

            using (new EditorGUI.DisabledScope(true))
            {
                EditorGUILayout.PropertyField(
                    _viewTemplate,
                    new GUIContent("View Template"));
            }

            if (_viewTemplate.objectReferenceValue == null)
            {
                EditorGUILayout.HelpBox(
                    "View Template is missing. Reimport or repair the Advertising package.",
                    MessageType.Error);
            }

            if (string.IsNullOrWhiteSpace(_previewLabel.stringValue))
            {
                EditorGUILayout.HelpBox(
                    "Preview Label is empty. The simulator will display 'Advertisement'.",
                    MessageType.Warning);
            }

            if (!resolved)
            {
                EditorGUILayout.HelpBox(
                    "Simulator prefab names must follow 'AdvertisingSimulation{Format}', for example 'AdvertisingSimulationRewardedInterstitial'.",
                    MessageType.Error);
            }
            else if (!formatDeclared)
            {
                EditorGUILayout.HelpBox(
                    $"No installed Advertising ad type declares format '{formatKey}'. Import the owning provider before previewing this format.",
                    MessageType.Error);
            }
            else
            {
                EditorGUILayout.HelpBox(
                    "Preview Label and Accent Color are visual-only. Format Key remains the source of behavior and provider routing.",
                    MessageType.Info);
            }

            bool changed = serializedObject.ApplyModifiedProperties();

            float actionWidth = 0f;
            actionWidth = EditorUiLayout.AccumulateButtonGroupWidth(
                actionWidth,
                "Open Layout in UI Builder",
                EditorUiStyles.CompactButton,
                176f);
            actionWidth = EditorUiLayout.AccumulateButtonGroupWidth(
                actionWidth,
                "Open Live Ad Preview",
                EditorUiStyles.PrimaryButton);

            using (new EditorGUI.DisabledScope(
                       _viewTemplate.objectReferenceValue == null ||
                       targets.Length != 1))
            {
                if (EditorUiLayout.CompactButton(
                        "Open Layout in UI Builder",
                        actionWidth))
                {
                    AssetDatabase.OpenAsset(
                        _viewTemplate.objectReferenceValue);
                }
            }

            using (new EditorGUI.DisabledScope(
                       !formatDeclared ||
                       _viewTemplate.objectReferenceValue == null ||
                       targets.Length != 1))
            {
                if (EditorUiLayout.PrimaryButton(
                        "Open Live Ad Preview",
                        actionWidth))
                {
                    AdvertisingSimulationPreviewWindow.Open(view, formatKey);
                }
            }

            if (changed)
            {
                AdvertisingSimulationPreviewWindow.RefreshIfShowing(view);
            }
        }

        internal static bool TryResolveFormat(
            AdvertisingSimulationView view,
            out string formatKey)
        {
            string prefabName = view == null ? string.Empty : view.gameObject.name;
            return AdvertisingEditorSimulationPresenter.TryResolveFormatKey(
                prefabName,
                out formatKey);
        }

        internal static bool TryGetFormatMetadata(
            string formatKey,
            out AdvertisingFormatAttribute format)
        {
            if (string.IsNullOrWhiteSpace(formatKey) ||
                !FormatMetadata.TryGetValue(formatKey, out format) ||
                format == null)
            {
                format = null;
                return false;
            }

            return true;
        }

        private static Dictionary<string, AdvertisingFormatAttribute>
            BuildFormatMetadata()
        {
            var formats =
                new Dictionary<string, AdvertisingFormatAttribute>(
                    StringComparer.Ordinal);
            var types = new List<Type>();

            foreach (Type type in TypeCache.GetTypesDerivedFrom<
                         AdvertisingPlacementAsset>())
            {
                types.Add(type);
            }

            types.Sort(
                (left, right) => string.Compare(
                    left.FullName,
                    right.FullName,
                    StringComparison.Ordinal));

            for (int index = 0; index < types.Count; index++)
            {
                AdvertisingFormatAttribute format =
                    AdvertisingAdMetadata.GetFormat(types[index]);

                if (format == null)
                {
                    continue;
                }

                if (formats.TryGetValue(
                        format.Key,
                        out AdvertisingFormatAttribute existing) &&
                    (existing.Behavior != format.Behavior ||
                     !string.Equals(
                         existing.DisplayName,
                         format.DisplayName,
                         StringComparison.Ordinal)))
                {
                    formats[format.Key] = null;
                    continue;
                }

                if (!formats.ContainsKey(format.Key))
                {
                    formats.Add(format.Key, format);
                }
            }

            return formats;
        }
    }

    internal sealed class AdvertisingSimulationPreviewWindow : EditorWindow
    {
        private static readonly Vector2 ReferenceResolution =
            new Vector2(1280f, 720f);

        [SerializeField]
        private AdvertisingSimulationView source;

        [SerializeField]
        private string formatKey;

        [SerializeField]
        private PreviewDevice device = PreviewDevice.GameViewLandscape;

        [SerializeField]
        private string placementId = "preview.ad";

        [SerializeField]
        private bool simulateSafeArea = true;

        [SerializeField]
        private AdvertisingSimulationAnchor anchor =
            AdvertisingSimulationAnchor.BottomCenter;

        [SerializeField]
        private bool adaptiveWidth = true;

        [SerializeField]
        private Vector2 referenceSize = new Vector2(320f, 50f);

        [SerializeField]
        private Color backgroundColor =
            new Color(0.12f, 0.18f, 0.28f, 1f);

        private VisualElement _previewFrame;
        private VisualElement _previewViewport;
        private VisualElement _previewCanvas;
        private VisualElement _previewContent;
        private Label _status;
        private GameObject _previewObject;
        private bool _refreshScheduled;

        public static void Open(
            AdvertisingSimulationView source,
            string formatKey)
        {
            var window = GetWindow<AdvertisingSimulationPreviewWindow>();
            window.titleContent = new GUIContent("Ad View Preview");
            window.minSize = new Vector2(520f, 520f);
            window.source = source;
            window.formatKey = formatKey;
            window.placementId = $"preview.{formatKey}";
            window.ApplyFormatDefaults();
            window.Show();
            window.BuildWindow();
        }

        public static void RefreshIfShowing(
            AdvertisingSimulationView changedSource)
        {
            AdvertisingSimulationPreviewWindow[] windows =
                Resources.FindObjectsOfTypeAll<
                    AdvertisingSimulationPreviewWindow>();

            for (int index = 0; index < windows.Length; index++)
            {
                if (windows[index].source == changedSource)
                {
                    windows[index].SchedulePreviewRefresh();
                }
            }
        }

        private void CreateGUI()
        {
            BuildWindow();
        }

        private void OnDisable()
        {
            DestroyPreviewObject();
        }

        private void BuildWindow()
        {
            VisualElement root = rootVisualElement;
            root.Clear();
            root.style.flexDirection = FlexDirection.Column;
            root.style.backgroundColor = new Color(0.075f, 0.085f, 0.105f, 1f);

            root.Add(BuildHeader());
            root.Add(BuildSettings());

            _previewFrame = new VisualElement();
            _previewFrame.style.flexGrow = 1f;
            _previewFrame.style.minHeight = 280f;
            _previewFrame.style.marginLeft = 12f;
            _previewFrame.style.marginRight = 12f;
            _previewFrame.style.marginTop = 8f;
            _previewFrame.style.marginBottom = 8f;
            _previewFrame.style.alignItems = Align.Center;
            _previewFrame.style.justifyContent = Justify.Center;
            _previewFrame.style.backgroundColor = new Color(0.025f, 0.03f, 0.04f, 1f);
            _previewFrame.style.overflow = Overflow.Hidden;
            SetRadius(_previewFrame, 8f);
            _previewFrame.RegisterCallback<GeometryChangedEvent>(
                HandlePreviewFrameGeometryChanged);
            root.Add(_previewFrame);

            _previewViewport = new VisualElement();
            _previewViewport.style.position = Position.Relative;
            _previewViewport.style.overflow = Overflow.Hidden;
            _previewViewport.style.backgroundColor = Color.black;
            _previewFrame.Add(_previewViewport);

            _previewCanvas = new VisualElement();
            _previewCanvas.style.position = Position.Absolute;
            _previewCanvas.style.left = 0f;
            _previewCanvas.style.top = 0f;
            _previewCanvas.style.backgroundColor =
                new Color(0.48f, 0.06f, 0.07f, 1f);
            _previewCanvas.style.transformOrigin = new TransformOrigin(
                Length.Percent(0f),
                Length.Percent(0f),
                0f);
            _previewViewport.Add(_previewCanvas);

            _previewContent = new VisualElement();
            _previewContent.style.position = Position.Absolute;
            _previewContent.style.left = 0f;
            _previewContent.style.right = 0f;
            _previewContent.style.top = 0f;
            _previewContent.style.bottom = 0f;
            _previewCanvas.Add(_previewContent);

            _status = new Label(
                "The preview uses a transient clone and never modifies the prefab.");
            _status.style.marginLeft = 14f;
            _status.style.marginRight = 14f;
            _status.style.marginBottom = 10f;
            _status.style.color = new Color(0.66f, 0.74f, 0.84f, 1f);
            root.Add(_status);

            UpdatePreviewCanvasSize();
            SchedulePreviewRefresh();
        }

        private VisualElement BuildHeader()
        {
            VisualElement header = new VisualElement();
            header.style.paddingLeft = 14f;
            header.style.paddingRight = 14f;
            header.style.paddingTop = 12f;
            header.style.paddingBottom = 8f;

            Label title = new Label("ADVERTISING VIEW PREVIEW");
            title.style.fontSize = 16f;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.color = new Color(0.9f, 0.94f, 1f, 1f);
            header.Add(title);

            Label subtitle = new Label(
                $"Format Key: {FormatKeyOrUnknown} · visual label remains editable on the prefab");
            subtitle.style.marginTop = 3f;
            subtitle.style.color = new Color(0.56f, 0.66f, 0.78f, 1f);
            header.Add(subtitle);
            return header;
        }

        private VisualElement BuildSettings()
        {
            VisualElement settings = new VisualElement();
            settings.style.marginLeft = 12f;
            settings.style.marginRight = 12f;
            settings.style.paddingLeft = 10f;
            settings.style.paddingRight = 10f;
            settings.style.paddingTop = 8f;
            settings.style.paddingBottom = 8f;
            settings.style.backgroundColor = new Color(0.11f, 0.125f, 0.15f, 1f);
            SetRadius(settings, 7f);

            var deviceField = new EnumField("Device", device);
            deviceField.RegisterValueChangedCallback(evt =>
            {
                device = (PreviewDevice)evt.newValue;
                UpdatePreviewCanvasSize();
                SchedulePreviewRefresh();
            });
            settings.Add(deviceField);

            var placementField = new TextField("Placement ID")
            {
                value = placementId
            };
            placementField.RegisterValueChangedCallback(evt =>
            {
                placementId = evt.newValue;
                SchedulePreviewRefresh();
            });
            settings.Add(placementField);

            var safeAreaField = new Toggle("Simulate Safe Area")
            {
                value = simulateSafeArea
            };
            safeAreaField.RegisterValueChangedCallback(evt =>
            {
                simulateSafeArea = evt.newValue;
                SchedulePreviewRefresh();
            });
            settings.Add(safeAreaField);

            if (IsDisplay)
            {
                var anchorField = new EnumField("Anchor", anchor);
                anchorField.RegisterValueChangedCallback(evt =>
                {
                    anchor = (AdvertisingSimulationAnchor)evt.newValue;
                    SchedulePreviewRefresh();
                });
                settings.Add(anchorField);

                var adaptiveField = new Toggle("Adaptive Width")
                {
                    value = adaptiveWidth
                };
                adaptiveField.RegisterValueChangedCallback(evt =>
                {
                    adaptiveWidth = evt.newValue;
                    SchedulePreviewRefresh();
                });
                settings.Add(adaptiveField);

                var sizeField = new Vector2Field("Reference Size")
                {
                    value = referenceSize
                };
                sizeField.RegisterValueChangedCallback(evt =>
                {
                    referenceSize = evt.newValue;
                    SchedulePreviewRefresh();
                });
                settings.Add(sizeField);

                var backgroundField = new ColorField("Background")
                {
                    value = backgroundColor
                };
                backgroundField.RegisterValueChangedCallback(evt =>
                {
                    backgroundColor = evt.newValue;
                    SchedulePreviewRefresh();
                });
                settings.Add(backgroundField);
            }

            return settings;
        }

        private void ApplyFormatDefaults()
        {
            AdvertisingSimulationViewOptions defaults =
                AdvertisingSimulationViewOptions.DefaultFor(
                    FormatKeyOrUnknown == "unknown"
                        ? "banner"
                        : FormatKeyOrUnknown);
            anchor = defaults.Anchor;
            adaptiveWidth = defaults.AdaptiveWidth;
            referenceSize = defaults.ReferenceSize;
            backgroundColor = defaults.BackgroundColor;
        }

        private void SchedulePreviewRefresh()
        {
            if (_refreshScheduled || rootVisualElement.panel == null)
            {
                return;
            }

            _refreshScheduled = true;
            rootVisualElement.schedule.Execute(() =>
            {
                _refreshScheduled = false;
                RebuildPreview();
            });
        }

        private void RebuildPreview()
        {
            DestroyPreviewObject();

            if (source == null || _previewContent == null)
            {
                SetStatus("Select a valid Advertising simulator prefab.", true);
                return;
            }

            string normalizedPlacement = string.IsNullOrWhiteSpace(placementId)
                ? $"preview.{FormatKeyOrUnknown}"
                : placementId.Trim();

            try
            {
                AdvertisingBehavior behavior = ResolveBehavior(formatKey);
                var definition = new AdvertisingPlacementDefinition(
                    normalizedPlacement,
                    formatKey,
                    behavior,
                    false,
                    TimeSpan.Zero,
                    0);
                AdvertisingSimulationViewOptions options = IsDisplay
                    ? new AdvertisingSimulationViewOptions(
                        referenceSize,
                        anchor,
                        adaptiveWidth,
                        backgroundColor)
                    : null;
                Vector2Int screenSize = GetDeviceResolution();
                Rect safeArea = GetSafeArea(screenSize);

                _previewObject = new GameObject("Advertising Preview Clone")
                {
                    hideFlags = HideFlags.HideAndDontSave
                };
                AdvertisingSimulationView preview =
                    _previewObject.AddComponent<AdvertisingSimulationView>();
                EditorUtility.CopySerialized(source, preview);
                preview.ConfigureEditorPreview(
                    _previewContent,
                    screenSize,
                    safeArea,
                    definition,
                    options,
                    () => SetStatus(
                        $"Clicked '{normalizedPlacement}'.",
                        false),
                    outcome => SetStatus(
                        $"Completion outcome: {outcome}.",
                        outcome == AdvertisingSimulationShowOutcome.Failed));
                SetStatus(
                    $"Live {formatKey} preview · {screenSize.x}×{screenSize.y}",
                    false);
            }
            catch (Exception exception)
            {
                DestroyPreviewObject();
                SetStatus(exception.Message, true);
            }
        }

        private void DestroyPreviewObject()
        {
            if (_previewObject != null)
            {
                DestroyImmediate(_previewObject);
                _previewObject = null;
            }

            _previewContent?.Clear();
        }

        private void HandlePreviewFrameGeometryChanged(GeometryChangedEvent evt)
        {
            UpdatePreviewCanvasSize();
        }

        private void UpdatePreviewCanvasSize()
        {
            if (_previewFrame == null ||
                _previewViewport == null ||
                _previewCanvas == null)
            {
                return;
            }

            float availableWidth = _previewFrame.resolvedStyle.width - 24f;
            float availableHeight = _previewFrame.resolvedStyle.height - 24f;

            if (float.IsNaN(availableWidth) ||
                float.IsNaN(availableHeight) ||
                availableWidth <= 0f ||
                availableHeight <= 0f)
            {
                return;
            }

            Vector2 logicalSize = GetLogicalPanelSize(GetDeviceResolution());
            float fit = Mathf.Min(
                availableWidth / logicalSize.x,
                availableHeight / logicalSize.y);
            fit = Mathf.Max(0.05f, fit);

            _previewViewport.style.width = logicalSize.x * fit;
            _previewViewport.style.height = logicalSize.y * fit;
            _previewCanvas.style.width = logicalSize.x;
            _previewCanvas.style.height = logicalSize.y;
            _previewCanvas.style.scale = new Scale(
                new Vector3(fit, fit, 1f));
        }

        private Vector2Int GetDeviceResolution()
        {
            switch (device)
            {
                case PreviewDevice.PhonePortrait:
                    return new Vector2Int(1080, 2400);
                case PreviewDevice.PhoneLandscape:
                    return new Vector2Int(2400, 1080);
                case PreviewDevice.TabletLandscape:
                    return new Vector2Int(2048, 1536);
                default:
                    return new Vector2Int(1280, 720);
            }
        }

        private Rect GetSafeArea(Vector2Int size)
        {
            if (!simulateSafeArea)
            {
                return new Rect(0f, 0f, size.x, size.y);
            }

            bool portrait = size.y > size.x;
            float horizontalInset = portrait ? size.x * 0.035f : size.x * 0.04f;
            float bottomInset = portrait ? size.y * 0.025f : size.y * 0.025f;
            float topInset = portrait ? size.y * 0.055f : size.y * 0.035f;
            return new Rect(
                horizontalInset,
                bottomInset,
                size.x - horizontalInset * 2f,
                size.y - bottomInset - topInset);
        }

        private static Vector2 GetLogicalPanelSize(Vector2Int screenSize)
        {
            float widthScale = screenSize.x / ReferenceResolution.x;
            float heightScale = screenSize.y / ReferenceResolution.y;
            float panelScale = Mathf.Lerp(widthScale, heightScale, 0.5f);
            return new Vector2(
                screenSize.x / panelScale,
                screenSize.y / panelScale);
        }

        private static AdvertisingBehavior ResolveBehavior(string key)
        {
            if (!AdvertisingSimulationViewEditor.TryGetFormatMetadata(
                    key,
                    out AdvertisingFormatAttribute format))
            {
                throw new InvalidOperationException(
                    $"No installed Advertising ad type declares format '{key}'.");
            }

            return format.Behavior;
        }

        private void SetStatus(string message, bool error)
        {
            if (_status == null)
            {
                return;
            }

            _status.text = message;
            _status.style.color = error
                ? new Color(1f, 0.46f, 0.46f, 1f)
                : new Color(0.66f, 0.82f, 0.72f, 1f);
        }

        private bool IsDisplay =>
            AdvertisingSimulationViewEditor.TryGetFormatMetadata(
                formatKey,
                out AdvertisingFormatAttribute format) &&
            format.Behavior == AdvertisingBehavior.Display;

        private string FormatKeyOrUnknown => string.IsNullOrWhiteSpace(formatKey)
            ? "unknown"
            : formatKey;

        private static void SetRadius(VisualElement element, float radius)
        {
            element.style.borderTopLeftRadius = radius;
            element.style.borderTopRightRadius = radius;
            element.style.borderBottomLeftRadius = radius;
            element.style.borderBottomRightRadius = radius;
        }

        private enum PreviewDevice
        {
            GameViewLandscape = 0,
            PhonePortrait = 1,
            PhoneLandscape = 2,
            TabletLandscape = 3
        }
    }
}
