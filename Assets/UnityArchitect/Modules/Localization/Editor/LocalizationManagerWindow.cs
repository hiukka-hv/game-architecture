using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.Localization.Editor
{
    public sealed class LocalizationManagerWindow : EditorWindow
    {
        private const string ApiKeySessionKey =
            "UnityArchitect.Localization.GoogleApiKey";
        private const string ApiKeyEnvironmentVariable =
            "UNITYARCHITECT_GOOGLE_TRANSLATE_API_KEY";
        private const string GoogleCloudTranslationSetupUrl =
            "https://docs.cloud.google.com/translate/docs/setup";
        private const string StatePrefix =
            "UnityArchitect.Localization.Manager.";
        private const string SelectedKeyRenameControlName =
            "UnityArchitect.Localization.SelectedKeyRename";
        private const string LocaleValueControlPrefix =
            "UnityArchitect.Localization.LocaleValue.";
        private const string LoadedStatusPrefix = "Loaded ";
        private const double DocumentRefreshDebounceSeconds = 0.15d;
        private const float TranslationWideThreshold = 640f;
        private static readonly string[] TabLabels =
        {
            "Languages",
            "Keys",
            "Tools",
            "Fonts"
        };
        private static readonly GUILayoutOption[] ToolbarOptions =
        {
            GUILayout.Height(EditorUiMetrics.ToolbarHeight)
        };
        private static readonly GUILayoutOption[] ConfigLabelOptions =
        {
            GUILayout.Width(128f)
        };
        private static readonly GUILayoutOption[] FixedKeyListOptions =
        {
            GUILayout.Width(260f),
            GUILayout.ExpandHeight(true)
        };
        private static readonly GUILayoutOption[] FlexibleKeyListOptions =
        {
            GUILayout.MinHeight(180f),
            GUILayout.ExpandWidth(true)
        };
        private static readonly GUILayoutOption[] SelectedKeyOptions =
        {
            GUILayout.ExpandWidth(true),
            GUILayout.ExpandHeight(true)
        };
        private static readonly GUILayoutOption[] LocaleLabelOptions =
        {
            GUILayout.Width(52f)
        };
        private static readonly GUILayoutOption[] TranslationEstimateOptions =
        {
            GUILayout.Width(168f)
        };
        private static readonly GUILayoutOption[] FullWidthActionOptions =
        {
            GUILayout.Height(EditorUiMetrics.ControlHeight),
            GUILayout.ExpandWidth(true)
        };
        private static readonly GUILayoutOption[] ReportDetailOptions =
        {
            GUILayout.MinHeight(36f)
        };
        private static readonly GUIContent RemoveLocaleContent =
            new GUIContent(
                "Remove",
                "Remove this locale and all of its localized values.");
        private static readonly GUIContent RemoveLocaleCompactContent =
            new GUIContent(
                "Del",
                "Remove this locale and all of its localized values.");
        private static readonly GUIContent ExcludeCsvChangeContent =
            new GUIContent(
                "Skip",
                "Exclude this change from the CSV import preview.");
        private static readonly GUIContent PrimaryFontContent =
            new GUIContent(
                "Primary TMP Font",
                "The font assigned to localized TMP labels.");
        private static readonly GUIContent FallbackFontsContent =
            new GUIContent(
                "Fallback TMP Fonts",
                "A short, ordered project-owned fallback chain.");
        private static readonly GUIContent DynamicSourceFontContent =
            new GUIContent(
                "Dynamic Source Font",
                "Optional .ttf/.otf source used to create a Dynamic TMP " +
                "Font Asset for development testing.");
        private static readonly GUIContent ExtraRuntimeCharactersContent =
            new GUIContent(
                "Extra Runtime Characters",
                "Characters created at runtime and therefore absent from " +
                "the localization tables, such as player-name alphabets.");
        private static readonly GUIContent ValidateOnBuildContent =
            new GUIContent(
                "Block Build When Invalid",
                "Opt-in build validation. Disabled by default.");
        private static readonly GUIContent UseTmpDefaultActionContent =
            new GUIContent(
                "Use Default",
                "Use the current TMP default as the primary font.");
        private static readonly GUIContent ApplyFallbacksActionContent =
            new GUIContent(
                "Fallbacks",
                "Apply the configured TMP fallback chain.");
        private static readonly GUIContent ExportCharacterSetActionContent =
            new GUIContent(
                "Export Set…",
                "Export the complete localization character set.");
        private static readonly GUIContent CreateDynamicFontActionContent =
            new GUIContent(
                "Create Font…",
                "Create a Dynamic TMP Font Asset from the source font.");
        private static readonly GUIContent SelectAllCsvActionContent =
            new GUIContent(
                "Select All",
                "Include every valid CSV preview change.");
        private static readonly GUIContent ApplyCsvActionContent =
            new GUIContent(
                "Apply",
                "Apply every selected CSV preview change.");
        private static readonly GUIContent DiscardCsvActionContent =
            new GUIContent(
                "Discard",
                "Discard the CSV import preview.");
        private static readonly GUIContent EnvironmentApiKeyLabelContent =
            new GUIContent(
                "Environment API Key",
                "Optional environment variable: " +
                ApiKeyEnvironmentVariable);
        private static readonly GUIContent SelectedKeyLabelContent =
            new GUIContent("Key");

        private enum ManagerTab
        {
            Languages,
            TextAndKeys,
            Tools,
            Fonts
        }

        private LocalizationConfig _config;
        private LocalizationEditorDocument _document;
        private LocalizationEditorDocument _savedDocument;
        private LocalizationCsvPreview _csvPreview;
        private LocalizationTranslationPreview _translationPreview;
        private LocalizationFontCoverageProfile _fontProfile;
        private LocalizationFontCoverageReport _fontReport;
        private SerializedObject _fontProfileObject;
        private LocalizationFontCoverageReport _cachedFontReport;
        private LocalizationTranslationPreview _cachedTranslationPreview;
        private ReorderableList _localeList;
        private readonly List<KeyListSnapshot> _keyRows =
            new List<KeyListSnapshot>();
        private readonly List<LocaleValueSnapshot> _localeValueRows =
            new List<LocaleValueSnapshot>();
        private readonly List<FontCoverageRowSnapshot> _fontCoverageRows =
            new List<FontCoverageRowSnapshot>();
        private readonly List<CsvChangeRowSnapshot> _csvChangeRows =
            new List<CsvChangeRowSnapshot>();
        private readonly List<TranslationRowSnapshot> _translationRows =
            new List<TranslationRowSnapshot>();
        private readonly EditorUiList.SearchFilter<KeyListSnapshot>
            _keySearchFilter =
                new EditorUiList.SearchFilter<KeyListSnapshot>(
                    MatchesKeySearch);
        private readonly GUIContent _translationEstimateContent =
            new GUIContent("0 strings · 0 chars");
        private readonly GUIContent _csvSelectionSummaryContent =
            new GUIContent();
        private readonly GUIContent _environmentApiKeyStatusContent =
            new GUIContent(
                "Not detected",
                "The environment key is read-only here and is never stored " +
                "in the project.");
        private readonly GUIContent _translationPreviewSummaryContent =
            new GUIContent();
        private readonly GUIContent _statusContent = new GUIContent();
        private string _statusContentSource;
        private bool _statusContentWasDirty;
        private LocalizationCsvPreview _cachedCsvPreview;
        private LocalizationEditorDocument _cachedCsvSourceDocument;
        private LocalizationEditorDocument _cachedCsvSelectedDocument;
        private List<string> _cachedCsvSelectionIssues = new List<string>();
        private int _cachedCsvDocumentRevision = -1;
        private int _csvSelectionGeneration;
        private int _cachedCsvSelectionGeneration = -1;
        private int _cachedCsvAddedValues;
        private int _cachedCsvUpdatedValues;
        private int _cachedCsvIncludedCount;
        private int _cachedCsvExcludedCount;
        private bool _cachedCsvSelectionValid;
        private int _selectedFontCoverageIndex = -1;
        private LocalizationCsvChange _selectedCsvChange;
        private int _selectedTranslationIndex = -1;
        private string[] _localeNames = Array.Empty<string>();
        private int _keyRowsVersion;
        private LocalizationCsvImportPolicy _csvPolicy =
            LocalizationCsvImportPolicy.MergeMissing;
        private ManagerTab _selectedTab;
        private string _customLocale = string.Empty;
        private string _newKey = string.Empty;
        private string _selectedKey = string.Empty;
        private string _renamedKey = string.Empty;
        private bool _isRenamingSelectedKey;
        private bool _focusRenamedKeyField;
        private string _filter = string.Empty;
        private string _translationSource = string.Empty;
        private string _translationPreviewKey = string.Empty;
        private string _fontPopulationStatus = string.Empty;
        private string _sessionApiKey = string.Empty;
        private string _environmentApiKey = string.Empty;
        private bool _showCustomLocale;
        private bool _showGoogleCredentials;
        private bool _isTranslating;
        private int _translationGeneration;
        private bool _documentRefreshScheduled;
        private double _documentRefreshDueTime;
        private string _status = "Select or create a LocalizationConfig.";
        private Vector2 _languageScroll;
        private Vector2 _keyListScroll;
        private Vector2 _keyDetailScroll;
        private Vector2 _toolsScroll;
        private Vector2 _fontScroll;

        private string EffectiveApiKey =>
            !string.IsNullOrEmpty(_sessionApiKey)
                ? _sessionApiKey
                : _environmentApiKey;

        [MenuItem("Tools/Unity Architect/Localization/Localization Manager")]
        public static void Open()
        {
            Open(null, null);
        }

        public static void Open(LocalizationConfig config)
        {
            Open(config, null);
        }

        public static void Open(LocalizationConfig config, string key)
        {
            LocalizationManagerWindow window =
                GetWindow<LocalizationManagerWindow>();
            window.titleContent = new GUIContent("Localization Manager");
            window.minSize = new Vector2(780f, 560f);
            LocalizationConfig requested = config != null
                ? config
                : window._config != null
                    ? window._config
                    : LocalizationConfigEditorUtility.GetActiveConfig();
            if (requested != window._config)
            {
                if (!window.CanLeaveCurrentDocument())
                {
                    window.Show();
                    window.Focus();
                    return;
                }
                window.SelectConfig(requested);
            }

            if (!string.IsNullOrEmpty(key) && window._document != null)
            {
                window._selectedTab = ManagerTab.TextAndKeys;
                window.SelectKey(key);
            }
            window.Show();
            window.Focus();
        }

        internal static bool TryCreateKey(
            LocalizationConfig config,
            string key,
            string fallbackValue,
            out string error)
        {
            error = string.Empty;
            if (config == null)
            {
                error = "Choose a LocalizationConfig first.";
                return false;
            }

            LocalizationManagerWindow openWindow = null;
            LocalizationManagerWindow[] windows =
                Resources.FindObjectsOfTypeAll<LocalizationManagerWindow>();
            for (int index = 0; index < windows.Length; index++)
            {
                if (windows[index] != null && windows[index]._config == config)
                {
                    openWindow = windows[index];
                    break;
                }
            }

            if (openWindow != null)
            {
                openWindow.RefreshDirtyState();
                if (openWindow.hasUnsavedChanges)
                {
                    openWindow.Show();
                    openWindow.Focus();
                    error =
                        "Localization Manager has unsaved changes for this " +
                        "config. Save or discard them before creating a key " +
                        "from the Inspector.";
                    return false;
                }
            }

            if (IsEditorBusy())
            {
                error =
                    "Wait until Play Mode, compilation, and asset updates " +
                    "are idle before creating a localization key.";
                return false;
            }

            try
            {
                LocalizationConfigEditorUtility.CreateKey(
                    config,
                    key,
                    fallbackValue);
                if (openWindow != null)
                {
                    string normalizedKey = key.Trim();
                    openWindow.SelectConfig(config);
                    openWindow._selectedTab = ManagerTab.TextAndKeys;
                    openWindow.SelectKey(normalizedKey);
                    openWindow.Repaint();
                }
                return true;
            }
            catch (Exception exception)
            {
                error = exception.Message;
                return false;
            }
        }

        private void OnEnable()
        {
            titleContent = new GUIContent("Localization Manager");
            minSize = new Vector2(780f, 560f);
            saveChangesMessage =
                "Save changes to the selected LocalizationConfig?";

            _sessionApiKey =
                SessionState.GetString(ApiKeySessionKey, string.Empty);
            _environmentApiKey = Environment.GetEnvironmentVariable(
                ApiKeyEnvironmentVariable) ?? string.Empty;
            _environmentApiKeyStatusContent.text =
                string.IsNullOrEmpty(_environmentApiKey)
                    ? "Not detected"
                    : "Detected";

            if (_config == null)
            {
                SelectConfig(
                    LocalizationConfigEditorUtility.GetActiveConfig());
            }
        }

        private void OnDisable()
        {
            CancelDocumentRefresh();
            _translationGeneration++;
            _fontProfileObject?.Dispose();
            _fontProfileObject = null;
            _fontProfile = null;
            SessionState.SetString(
                ApiKeySessionKey,
                _sessionApiKey ?? string.Empty);
            SaveEditorState();
        }

        public override void SaveChanges()
        {
            if (TrySaveDocument())
            {
                base.SaveChanges();
            }
        }

        public override void DiscardChanges()
        {
            if (_savedDocument != null)
            {
                _document = _savedDocument.Clone();
                ReconcileEditorState();
            }

            hasUnsavedChanges = false;
            base.DiscardChanges();
        }

        private void OnGUI()
        {
            if (_focusRenamedKeyField &&
                Event.current.rawType == EventType.MouseDown)
            {
                _focusRenamedKeyField = false;
            }

            EditorGUILayout.Space(EditorUiMetrics.OuterPadding);
            EditorUiLayout.DrawPageHeader(
                "Localization Manager",
                "Manage languages, translation keys, CSV workflows, and " +
                "font coverage from one authoring surface.");
            EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
            DrawConfigBar();

            if (_document == null)
            {
                EditorGUILayout.HelpBox(_status, MessageType.Info);
                return;
            }

            _selectedTab = (ManagerTab)GUILayout.Toolbar(
                (int)_selectedTab,
                TabLabels,
                ToolbarOptions);
            EditorGUILayout.Space(5f);

            bool editorBusy = IsEditorBusy();
            if (editorBusy)
            {
                EditorGUILayout.HelpBox(
                    GetEditingLockMessage(),
                    MessageType.Info);
            }

            using (new EditorGUI.DisabledScope(editorBusy))
            {
                switch (_selectedTab)
                {
                    case ManagerTab.Languages:
                        DrawLanguagesTab();
                        break;
                    case ManagerTab.TextAndKeys:
                        DrawTranslationsTab();
                        break;
                    case ManagerTab.Tools:
                        DrawToolsTab();
                        break;
                    case ManagerTab.Fonts:
                        DrawFontsTab();
                        break;
                }
            }

            DrawFooter();
        }

        private void DrawConfigBar()
        {
            bool stacked = EditorGUIUtility.currentViewWidth < 420f;
            if (stacked)
            {
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    EditorGUILayout.LabelField(
                        "Localization Config",
                        EditorUiStyles.SectionTitle);
                    DrawConfigSelector();
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        GUILayout.FlexibleSpace();
                        DrawConfigActions();
                    }
                }
                return;
            }

            using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField(
                    "Localization Config",
                    EditorUiStyles.SectionTitle,
                    ConfigLabelOptions);
                DrawConfigSelector();
                DrawConfigActions();
            }
        }

        private void DrawConfigSelector()
        {
            LocalizationConfig selected =
                (LocalizationConfig)EditorGUILayout.ObjectField(
                    _config,
                    typeof(LocalizationConfig),
                    false);
            if (selected == _config)
            {
                return;
            }

            if (CanLeaveCurrentDocument())
            {
                SelectConfig(selected);
            }
            else
            {
                GUIUtility.ExitGUI();
            }
        }

        private void DrawConfigActions()
        {
            using (new EditorGUI.DisabledScope(IsEditorBusy()))
            {
                if (EditorUiLayout.CompactButton("Create", 68f))
                {
                    CreateConfig();
                }

                using (new EditorGUI.DisabledScope(_config == null))
                {
                    if (EditorUiLayout.CompactButton("Reload", 68f) &&
                        CanLeaveCurrentDocument())
                    {
                        SelectConfig(_config);
                    }
                }
            }
        }

        private void DrawLanguagesTab()
        {
            EditorGUILayout.HelpBox(
                "Every language listed here is available to the app and " +
                "appears automatically for every translation key.",
                MessageType.Info);

            using (new EditorGUILayout.HorizontalScope())
            {
                if (EditorUiLayout.CompactButton(
                        "Add",
                        EditorUiMetrics.StandardActionWidth,
                        "Add a language from the locale picker."))
                {
                    PopupWindow.Show(
                        GUILayoutUtility.GetLastRect(),
                        new LocalizationLocalePicker(
                            _document.GetLocaleNames(),
                            locale =>
                            {
                                if (this != null)
                                {
                                    AddLocale(locale);
                                }
                            }));
                }

                    if (EditorUiLayout.CompactButton(
                        _showCustomLocale
                            ? "Hide"
                            : "Custom",
                        EditorUiMetrics.StandardActionWidth,
                        "Show or hide custom locale entry."))
                {
                    _showCustomLocale = !_showCustomLocale;
                }
            }

            if (_showCustomLocale)
            {
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        _customLocale = EditorGUILayout.TextField(
                            "Locale Code",
                            _customLocale);
                        using (new EditorGUI.DisabledScope(
                                   string.IsNullOrWhiteSpace(_customLocale)))
                        {
                            if (EditorUiLayout.CompactButton("Add", 56f))
                            {
                                AddLocale(_customLocale);
                            }
                        }
                    }

                    string custom = _customLocale?.Trim();
                    if (!string.IsNullOrEmpty(custom) &&
                        !IsKnownCulture(custom))
                    {
                        EditorGUILayout.HelpBox(
                            "This custom locale is valid for project-defined " +
                            "content, but formatting will use invariant " +
                            "culture and Google Translation may reject it.",
                            MessageType.Warning);
                    }
                }
            }

            EditorGUILayout.Space(4f);
            _languageScroll = EditorGUILayout.BeginScrollView(_languageScroll);
            _localeList?.DoLayoutList();
            EditorGUILayout.EndScrollView();
        }

        private void RebuildLocaleList()
        {
            if (_document == null)
            {
                _localeList = null;
                _localeNames = Array.Empty<string>();
                return;
            }

            _localeNames = _document.GetLocaleNames();
            _localeList = new ReorderableList(
                _document.Locales,
                typeof(LocalizationEditorLocale),
                true,
                true,
                false,
                false)
            {
                elementHeight = EditorGUIUtility.singleLineHeight + 6f,
                drawHeaderCallback = DrawLocaleHeader,
                drawElementCallback = DrawLocaleRow,
                onReorderCallback = _ =>
                {
                    _status = "Language order changed in memory.";
                    _document.Touch();
                    _localeNames = _document.GetLocaleNames();
                    RebuildKeyRows();
                    RefreshDirtyState();
                }
            };
        }

        private static void DrawLocaleHeader(Rect rect)
        {
            GetLocaleColumnRects(
                rect,
                out Rect localeRect,
                out Rect languageRect,
                out Rect defaultRect,
                out Rect fallbackRect,
                out Rect removeRect);
            EditorGUI.LabelField(localeRect, "Locale");
            if (languageRect.width > 0f)
            {
                EditorGUI.LabelField(languageRect, "Language");
            }
            EditorGUI.LabelField(
                defaultRect,
                defaultRect.width >= 48f ? "Default" : "Def");
            EditorGUI.LabelField(
                fallbackRect,
                fallbackRect.width >= 52f ? "Fallback" : "Back");
        }

        private void DrawLocaleRow(
            Rect rect,
            int index,
            bool isActive,
            bool isFocused)
        {
            if (index < 0 || index >= _document.Locales.Count)
            {
                return;
            }

            rect.y += 3f;
            rect.height = EditorGUIUtility.singleLineHeight;
            GetLocaleColumnRects(
                rect,
                out Rect localeRect,
                out Rect languageRect,
                out Rect defaultRect,
                out Rect fallbackRect,
                out Rect removeRect);

            LocalizationEditorLocale locale = _document.Locales[index];
            EditorGUI.LabelField(localeRect, locale.Locale);
            if (languageRect.width > 0f)
            {
                EditorGUI.LabelField(
                    languageRect,
                    GetLocaleDisplayName(locale.Locale));
            }

            bool isDefault = string.Equals(
                locale.Locale,
                _document.DefaultLocale,
                StringComparison.OrdinalIgnoreCase);
            if (EditorGUI.Toggle(defaultRect, isDefault) && !isDefault)
            {
                _document.DefaultLocale = locale.Locale;
                MarkDocumentChanged();
            }

            bool isFallback = string.Equals(
                locale.Locale,
                _document.FallbackLocale,
                StringComparison.OrdinalIgnoreCase);
            if (EditorGUI.Toggle(fallbackRect, isFallback) && !isFallback)
            {
                _document.FallbackLocale = locale.Locale;
                MarkDocumentChanged();
            }

            GUIContent removeContent = removeRect.width >= 60f
                ? RemoveLocaleContent
                : RemoveLocaleCompactContent;
            if (GUI.Button(removeRect, removeContent))
            {
                RemoveLocale(locale);
                GUIUtility.ExitGUI();
            }
        }

        private static void GetLocaleColumnRects(
            Rect rect,
            out Rect localeRect,
            out Rect languageRect,
            out Rect defaultRect,
            out Rect fallbackRect,
            out Rect removeRect)
        {
            const float gap = 5f;
            bool showLanguage = rect.width >= 380f;
            float defaultWidth = rect.width >= 300f ? 48f : 38f;
            float fallbackWidth = rect.width >= 300f ? 52f : 42f;
            float removeWidth = rect.width >= 340f ? 64f : 42f;
            int gapCount = showLanguage ? 4 : 3;
            float availableForText = Mathf.Max(
                0f,
                rect.width - defaultWidth - fallbackWidth - removeWidth -
                gap * gapCount);
            float localeWidth = showLanguage
                ? Mathf.Min(72f, availableForText)
                : availableForText;
            float languageWidth = showLanguage
                ? Mathf.Max(0f, availableForText - localeWidth)
                : 0f;
            float x = rect.x;

            localeRect = new Rect(x, rect.y, localeWidth, rect.height);
            x += localeWidth + gap;
            languageRect = showLanguage
                ? new Rect(x, rect.y, languageWidth, rect.height)
                : new Rect(x, rect.y, 0f, rect.height);
            if (showLanguage)
            {
                x += languageWidth + gap;
            }
            defaultRect = new Rect(x, rect.y, defaultWidth, rect.height);
            x += defaultWidth + gap;
            fallbackRect = new Rect(x, rect.y, fallbackWidth, rect.height);
            x += fallbackWidth + gap;
            removeRect = new Rect(x, rect.y, removeWidth, rect.height);
        }

        private void DrawTranslationsTab()
        {
            if (EditorGUIUtility.currentViewWidth < TranslationWideThreshold)
            {
                DrawKeyList(false);
                GUILayout.Space(6f);
                DrawSelectedKey();
                return;
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                DrawKeyList(true);
                GUILayout.Space(6f);
                DrawSelectedKey();
            }
        }

        private void DrawKeyList(bool fixedWidth)
        {
            using (new EditorGUILayout.VerticalScope(
                       EditorStyles.helpBox,
                       fixedWidth
                           ? FixedKeyListOptions
                           : FlexibleKeyListOptions))
            {
                EditorUiLayout.DrawSectionHeader("Keys");
                _filter = EditorGUILayout.TextField(
                    GUIContent.none,
                    _filter,
                    EditorStyles.toolbarSearchField);

                using (new EditorGUILayout.HorizontalScope())
                {
                    _newKey = EditorGUILayout.TextField(_newKey);
                    if (EditorUiLayout.CompactButton("Add", 48f))
                    {
                        AddKey();
                    }
                }

                _keyListScroll = EditorGUILayout.BeginScrollView(
                    _keyListScroll);
                IReadOnlyList<int> visible =
                    _keySearchFilter.GetVisibleIndices(
                        _keyRows,
                        _filter,
                        _keyRowsVersion);
                for (int visibleIndex = 0;
                     visibleIndex < visible.Count;
                     visibleIndex++)
                {
                    KeyListSnapshot row = _keyRows[visible[visibleIndex]];
                    bool selected = string.Equals(
                        row.Key,
                        _selectedKey,
                        StringComparison.Ordinal);
                    if (EditorUiList.SelectableRow(
                            row.Primary,
                            row.Secondary,
                            null,
                            selected))
                    {
                        SelectKey(row.Key);
                    }
                }

                if (visible.Count == 0)
                {
                    EditorGUILayout.HelpBox(
                        _keyRows.Count == 0
                            ? "Add a localization key to begin."
                            : "No localization key matches this search.",
                        MessageType.Info);
                }
                EditorGUILayout.EndScrollView();
            }
        }

        private void DrawSelectedKey()
        {
            using (new EditorGUILayout.VerticalScope(
                       EditorStyles.helpBox,
                       SelectedKeyOptions))
            {
                if (string.IsNullOrEmpty(_selectedKey) ||
                    !_document.ContainsKey(_selectedKey))
                {
                    EditorGUILayout.HelpBox(
                        "Select a key or add a new one.",
                        MessageType.Info);
                    return;
                }

                EditorUiLayout.DrawSectionHeader("Selected Key");
                bool stacked = EditorGUIUtility.currentViewWidth < 420f;
                if (stacked)
                {
                    DrawSelectedKeyField();

                    using (new EditorGUILayout.HorizontalScope())
                    {
                        DrawSelectedKeyActions(true);
                    }
                }
                else
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        DrawSelectedKeyField();
                        DrawSelectedKeyActions(false);
                    }
                }

                _keyDetailScroll = EditorGUILayout.BeginScrollView(
                    _keyDetailScroll);
                for (int index = 0; index < _localeValueRows.Count; index++)
                {
                    DrawLocaleValue(_localeValueRows[index]);
                }

                EditorGUILayout.Space(6f);
                DrawKeyTranslation();
                EditorGUILayout.EndScrollView();
            }
        }

        private void DrawSelectedKeyField()
        {
            if (!_isRenamingSelectedKey)
            {
                Rect position = EditorGUILayout.GetControlRect();
                Rect valuePosition = EditorGUI.PrefixLabel(
                    position,
                    SelectedKeyLabelContent);
                EditorGUI.SelectableLabel(
                    valuePosition,
                    _selectedKey,
                    EditorStyles.textField);
                return;
            }

            _renamedKey = EditorUiLayout.DrawFocusedTextField(
                SelectedKeyLabelContent,
                _renamedKey,
                SelectedKeyRenameControlName);
            if (_focusRenamedKeyField &&
                Event.current.type == EventType.Repaint)
            {
                EditorGUI.FocusTextInControl(SelectedKeyRenameControlName);
                _focusRenamedKeyField = false;
                Repaint();
            }
        }

        private void DrawSelectedKeyActions(bool expand)
        {
            if (_isRenamingSelectedKey)
            {
                if (DrawSelectedKeyAction("Save", expand))
                {
                    RenameSelectedKey();
                }

                if (DrawSelectedKeyAction("Cancel", expand))
                {
                    CancelSelectedKeyRename();
                }
                return;
            }

            if (DrawSelectedKeyAction("Rename", expand))
            {
                BeginSelectedKeyRename();
            }

            if (DrawSelectedKeyAction("Remove", expand))
            {
                RemoveSelectedKey();
                GUIUtility.ExitGUI();
            }
        }

        private static bool DrawSelectedKeyAction(
            string label,
            bool expand)
        {
            return expand
                ? GUILayout.Button(
                    label,
                    FullWidthActionOptions)
                : EditorUiLayout.CompactButton(label, 68f);
        }

        private void BeginSelectedKeyRename()
        {
            _isRenamingSelectedKey = true;
            _renamedKey = _selectedKey;
            FocusSelectedKeyRename();
        }

        private void CancelSelectedKeyRename()
        {
            ResetSelectedKeyRename();
            GUI.FocusControl(null);
            Repaint();
        }

        private void ResetSelectedKeyRename()
        {
            _isRenamingSelectedKey = false;
            _focusRenamedKeyField = false;
            _renamedKey = _selectedKey;
        }

        private void FocusSelectedKeyRename()
        {
            _focusRenamedKeyField = true;
            Repaint();
        }

        private void DrawLocaleValue(LocaleValueSnapshot row)
        {
            LocalizationEditorLocale locale = row.Locale;
            LocalizationEditorEntry entry = row.Entry;

            using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField(
                    row.Label,
                    EditorStyles.boldLabel,
                    LocaleLabelOptions);

                string currentValue = entry?.Value ?? string.Empty;
                float fieldHeight = currentValue.IndexOf('\n') >= 0
                    ? 36f
                    : EditorGUIUtility.singleLineHeight + 2f;
                EditorGUI.BeginChangeCheck();
                string nextValue = EditorUiLayout.DrawFocusedTextArea(
                    GUIContent.none,
                    currentValue,
                    row.ControlName,
                    fieldHeight);
                if (EditorGUI.EndChangeCheck())
                {
                    if (entry == null)
                    {
                        if (!string.IsNullOrEmpty(nextValue))
                        {
                            entry = new LocalizationEditorEntry
                            {
                                Key = _selectedKey,
                                Value = nextValue
                            };
                            locale.Entries.Add(entry);
                            row.Entry = entry;
                        }
                    }
                    else if (!row.IsFallback &&
                             string.IsNullOrEmpty(nextValue))
                    {
                        locale.Entries.Remove(entry);
                        row.Entry = null;
                    }
                    else
                    {
                        entry.Value = nextValue;
                    }

                    ScheduleDocumentRefresh();
                }

            }
        }

        private string BuildLocaleValueTooltip(
            string locale,
            bool isMissing,
            string fallbackValue)
        {
            List<string> roles = new List<string>();
            if (string.Equals(
                    locale,
                    _translationSource,
                    StringComparison.OrdinalIgnoreCase))
            {
                roles.Add("translation source");
            }
            if (string.Equals(
                    locale,
                    _document.DefaultLocale,
                    StringComparison.OrdinalIgnoreCase))
            {
                roles.Add("default");
            }
            if (string.Equals(
                    locale,
                    _document.FallbackLocale,
                    StringComparison.OrdinalIgnoreCase))
            {
                roles.Add("fallback");
            }

            string tooltip = GetLocaleDisplayName(locale);
            if (roles.Count > 0)
            {
                tooltip += " · " + string.Join(", ", roles);
            }
            if (isMissing)
            {
                tooltip += "\nMissing value; runtime fallback: " +
                           fallbackValue;
            }
            return tooltip;
        }

        private void DrawKeyTranslation()
        {
            LocalizationEditorLocale source =
                _document.FindLocale(_translationSource);
            LocalizationEditorEntry sourceEntry =
                source?.FindEntry(_selectedKey);
            int targetCount = Math.Max(0, _document.Locales.Count - 1);
            bool unavailable = string.IsNullOrEmpty(EffectiveApiKey) ||
                               sourceEntry == null ||
                               string.IsNullOrEmpty(sourceEntry.Value) ||
                               targetCount == 0;

            using (new EditorGUI.DisabledScope(
                       unavailable || _isTranslating))
            {
                if (EditorUiLayout.PrimaryButton(
                        _isTranslating
                            ? "Translating..."
                            : "Translate All Languages"))
                {
                    TranslateSelectedKeyAsync();
                }
            }

            if (string.IsNullOrEmpty(EffectiveApiKey))
            {
                EditorGUILayout.HelpBox(
                    "Configure a Google Cloud API key in Tools.",
                    MessageType.Info);
            }
            else if (sourceEntry == null ||
                     string.IsNullOrEmpty(sourceEntry.Value))
            {
                EditorGUILayout.HelpBox(
                    $"Enter a value for source language '{_translationSource}'.",
                    MessageType.Info);
            }

            if (_translationPreview == null ||
                !string.Equals(
                    _translationPreviewKey,
                    _selectedKey,
                    StringComparison.Ordinal))
            {
                return;
            }

            DrawTranslationPreview();
        }

        private void DrawToolsTab()
        {
            _toolsScroll = EditorGUILayout.BeginScrollView(_toolsScroll);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField(
                        "Google Cloud Translation",
                        EditorUiStyles.SectionTitle);
                    GUILayout.FlexibleSpace();
                    EditorGUILayout.LabelField(
                        GetCredentialStatus(),
                        EditorStyles.miniLabel,
                        GUILayout.Width(138f));
                    if (EditorUiLayout.CompactButton("Setup", 52f))
                    {
                        Application.OpenURL(GoogleCloudTranslationSetupUrl);
                    }
                }

                EditorGUILayout.LabelField(
                    "Only missing or empty values are translated. Results " +
                    "remain a preview until applied.",
                    EditorStyles.wordWrappedMiniLabel);

                if (_localeNames.Length == 0)
                {
                    EditorGUILayout.HelpBox(
                        "Add at least one language before configuring " +
                        "translation.",
                        MessageType.Warning);
                    return;
                }

                int sourceIndex = FindLocaleIndex(_translationSource);
                sourceIndex = Mathf.Max(0, sourceIndex);
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUI.BeginChangeCheck();
                    sourceIndex = EditorGUILayout.Popup(
                        "Source Language",
                        sourceIndex,
                        _localeNames);
                    if (EditorGUI.EndChangeCheck())
                    {
                        CancelActiveTranslation(
                            "Source language changed.");
                        _translationSource = _localeNames[sourceIndex];
                        RebuildLocaleValueRows();
                        RefreshTranslationEstimate();
                    }

                    EditorGUILayout.LabelField(
                        _translationEstimateContent,
                        EditorStyles.miniLabel,
                        TranslationEstimateOptions);
                }

                _showGoogleCredentials = EditorGUILayout.Foldout(
                    _showGoogleCredentials,
                    "Credentials",
                    true);
                if (_showGoogleCredentials)
                {
                    using (new EditorGUI.IndentLevelScope())
                    {
                        using (new EditorGUILayout.HorizontalScope())
                        {
                            string nextKey =
                                EditorGUILayout.PasswordField(
                                    "Session API Key",
                                    _sessionApiKey ?? string.Empty);
                            if (!string.Equals(
                                    nextKey,
                                    _sessionApiKey,
                                    StringComparison.Ordinal))
                            {
                                CancelActiveTranslation(
                                    "Translation credentials changed.");
                                _sessionApiKey = nextKey;
                                SessionState.SetString(
                                    ApiKeySessionKey,
                                    _sessionApiKey);
                            }

                            using (new EditorGUI.DisabledScope(
                                       string.IsNullOrEmpty(
                                           _sessionApiKey)))
                            {
                                if (EditorUiLayout.CompactButton(
                                        "Clear",
                                        52f))
                                {
                                    CancelActiveTranslation(
                                        "Translation credentials changed.");
                                    _sessionApiKey = string.Empty;
                                    SessionState.EraseString(
                                        ApiKeySessionKey);
                                }
                            }
                        }

                        EditorGUILayout.LabelField(
                            EnvironmentApiKeyLabelContent,
                            _environmentApiKeyStatusContent,
                            EditorStyles.miniLabel);
                    }
                }
            }

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorUiLayout.DrawSectionHeader("CSV");
                _csvPolicy =
                    (LocalizationCsvImportPolicy)EditorGUILayout.EnumPopup(
                        "Import Policy",
                        _csvPolicy);

                using (new EditorGUILayout.HorizontalScope())
                {
                    if (EditorUiLayout.CompactButton(
                            "Export",
                            EditorUiMetrics.StandardActionWidth,
                            "Export localization data as CSV."))
                    {
                        ExportCsv();
                    }
                    if (EditorUiLayout.CompactButton(
                            "Preview",
                            EditorUiMetrics.StandardActionWidth,
                            "Preview a CSV import before applying it."))
                    {
                        PreviewCsvImport();
                    }
                }

                DrawCsvPreview();
            }
            EditorGUILayout.EndScrollView();
        }

        private void DrawFontsTab()
        {
            _fontScroll = EditorGUILayout.BeginScrollView(_fontScroll);
            EditorGUILayout.HelpBox(
                "Check every real localized string against the project's " +
                "TMP primary and fallback fonts. Font files remain owned by " +
                "the consuming game; Localization never downloads or bundles " +
                "a font.",
                MessageType.Info);

            EditorUiLayout.DrawSectionHeader("Coverage Profile");
            if (EditorGUIUtility.currentViewWidth < 420f)
            {
                using (new EditorGUILayout.VerticalScope(
                           EditorStyles.helpBox))
                {
                    DrawCoverageProfileSelection(true);
                }
            }
            else
            {
                using (new EditorGUILayout.HorizontalScope(
                           EditorStyles.helpBox))
                {
                    DrawCoverageProfileSelection(false);
                }
            }

            if (_fontProfile == null)
            {
                EditorGUILayout.HelpBox(
                    "Create or select one profile for this LocalizationConfig.",
                    MessageType.Info);
                EditorGUILayout.EndScrollView();
                return;
            }

            if (_fontProfile.LocalizationConfig != _config)
            {
                EditorGUILayout.HelpBox(
                    "The selected profile belongs to a different " +
                    "LocalizationConfig.",
                    MessageType.Error);
            }

            SerializedObject profileObject =
                GetFontProfileObject();
            profileObject.Update();
            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(
                profileObject.FindProperty("primaryFont"),
                PrimaryFontContent);
            EditorGUILayout.PropertyField(
                profileObject.FindProperty("fallbackFonts"),
                FallbackFontsContent,
                true);
            EditorGUILayout.PropertyField(
                profileObject.FindProperty("dynamicSourceFont"),
                DynamicSourceFontContent);
            EditorGUILayout.PropertyField(
                profileObject.FindProperty("extraRuntimeCharacters"),
                ExtraRuntimeCharactersContent);
            EditorGUILayout.PropertyField(
                profileObject.FindProperty("validateOnBuild"),
                ValidateOnBuildContent);
            if (EditorGUI.EndChangeCheck() &&
                profileObject.ApplyModifiedProperties())
            {
                _fontReport = null;
                _fontPopulationStatus = string.Empty;
            }

            DrawFontChainSummary();

            if (EditorGUIUtility.currentViewWidth < 420f)
            {
                DrawUseTmpDefaultAction(true);
                DrawApplyFallbacksAction(true);
            }
            else
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    DrawUseTmpDefaultAction(false);
                    DrawApplyFallbacksAction(false);
                }
            }

            using (new EditorGUI.DisabledScope(
                       _fontProfile.PrimaryFont == null))
            {
                if (EditorUiLayout.PrimaryButton("Check All Languages"))
                {
                    ExecuteFontAction(
                        () =>
                        {
                            LocalizationFontPopulationResult population =
                                LocalizationFontCoverageUtility
                                    .PopulateDynamicFonts(_fontProfile);
                            _fontReport =
                                LocalizationFontCoverageUtility.Analyze(
                                    _fontProfile);
                            _fontPopulationStatus =
                                BuildFontPopulationStatus(population);
                            _status = _fontReport.IsReady
                                ? "Font coverage is ready."
                                : "Font coverage needs attention.";
                        });
                }
            }

            if (EditorGUIUtility.currentViewWidth < 480f)
            {
                DrawExportCharacterSetAction(true);
                DrawCreateDynamicFontAction(true);
            }
            else
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    DrawExportCharacterSetAction(false);
                    DrawCreateDynamicFontAction(false);
                }
            }

            if (!string.IsNullOrEmpty(_fontPopulationStatus))
            {
                EditorGUILayout.HelpBox(
                    _fontPopulationStatus,
                    MessageType.Info);
            }

            DrawFontCoverageReport();
            EditorGUILayout.EndScrollView();
        }

        private void DrawCoverageProfileSelection(bool expand)
        {
            LocalizationFontCoverageProfile selected =
                (LocalizationFontCoverageProfile)EditorGUILayout.ObjectField(
                    "Coverage Profile",
                    _fontProfile,
                    typeof(LocalizationFontCoverageProfile),
                    false);
            if (selected != _fontProfile)
            {
                SetFontProfile(selected);
                _fontReport = null;
                _fontPopulationStatus = string.Empty;
            }

            bool clicked = expand
                ? GUILayout.Button(
                    "Create Profile",
                    FullWidthActionOptions)
                : EditorUiLayout.CompactButton("Create", 68f);
            if (clicked)
            {
                CreateFontProfile();
            }
        }

        private SerializedObject GetFontProfileObject()
        {
            if (_fontProfile == null)
            {
                _fontProfileObject = null;
                return null;
            }

            if (_fontProfileObject == null ||
                _fontProfileObject.targetObject != _fontProfile)
            {
                _fontProfileObject?.Dispose();
                _fontProfileObject = new SerializedObject(_fontProfile);
            }
            return _fontProfileObject;
        }

        private void SetFontProfile(LocalizationFontCoverageProfile profile)
        {
            _fontProfileObject?.Dispose();
            _fontProfileObject = null;
            _fontProfile = profile;
            if (_fontProfile != null)
            {
                _fontProfileObject = new SerializedObject(_fontProfile);
            }
        }

        private void DrawUseTmpDefaultAction(bool expand)
        {
            using (new EditorGUI.DisabledScope(
                       TMP_Settings.instance == null ||
                       TMP_Settings.defaultFontAsset == null))
            {
                bool clicked = expand
                    ? GUILayout.Button(
                        UseTmpDefaultActionContent,
                        FullWidthActionOptions)
                    : EditorUiLayout.CompactButton(
                        UseTmpDefaultActionContent,
                        96f);
                if (clicked)
                {
                    using (SerializedObject profileObject =
                           new SerializedObject(_fontProfile))
                    {
                        profileObject.Update();
                        profileObject.FindProperty("primaryFont")
                            .objectReferenceValue = TMP_Settings.defaultFontAsset;
                        profileObject.ApplyModifiedProperties();
                    }
                    _fontReport = null;
                }
            }
        }

        private void DrawApplyFallbacksAction(bool expand)
        {
            using (new EditorGUI.DisabledScope(
                       _fontProfile.PrimaryFont == null))
            {
                bool clicked = expand
                    ? GUILayout.Button(
                        ApplyFallbacksActionContent,
                        FullWidthActionOptions)
                    : EditorUiLayout.CompactButton(
                        ApplyFallbacksActionContent,
                        96f);
                if (clicked)
                {
                    ExecuteFontAction(
                        () =>
                        {
                            LocalizationFontCoverageUtility.ApplyFallbacks(
                                _fontProfile);
                            _fontReport =
                                LocalizationFontCoverageUtility.Analyze(
                                    _fontProfile);
                            _status = "TMP fallback chain applied.";
                        });
                }
            }
        }

        private void DrawExportCharacterSetAction(bool expand)
        {
            using (new EditorGUI.DisabledScope(
                       _fontProfile.LocalizationConfig == null))
            {
                bool clicked = expand
                    ? GUILayout.Button(
                        ExportCharacterSetActionContent,
                        FullWidthActionOptions)
                    : EditorUiLayout.CompactButton(
                        ExportCharacterSetActionContent,
                        96f);
                if (clicked)
                {
                    ExportFontCharacterSet();
                }
            }
        }

        private void DrawCreateDynamicFontAction(bool expand)
        {
            using (new EditorGUI.DisabledScope(
                       _fontProfile.DynamicSourceFont == null))
            {
                bool clicked = expand
                    ? GUILayout.Button(
                        CreateDynamicFontActionContent,
                        FullWidthActionOptions)
                    : EditorUiLayout.CompactButton(
                        CreateDynamicFontActionContent,
                        96f);
                if (clicked)
                {
                    CreateDynamicFontAsset();
                }
            }
        }

        private void CreateFontProfile()
        {
            string path = EditorUtility.SaveFilePanelInProject(
                "Create Localization Font Coverage Profile",
                "LocalizationFontCoverageProfile",
                "asset",
                "Choose where to save the Editor-only font coverage profile.");
            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            ExecuteFontAction(
                () =>
                {
                    LocalizationFontCoverageProfile profile =
                        CreateInstance<LocalizationFontCoverageProfile>();
                    AssetDatabase.CreateAsset(profile, path);
                    using (SerializedObject profileObject =
                           new SerializedObject(profile))
                    {
                        profileObject.FindProperty("localizationConfig")
                            .objectReferenceValue = _config;
                        if (TMP_Settings.instance != null)
                        {
                            profileObject.FindProperty("primaryFont")
                                .objectReferenceValue =
                                TMP_Settings.defaultFontAsset;
                        }
                        profileObject.ApplyModifiedPropertiesWithoutUndo();
                    }
                    AssetDatabase.SaveAssets();
                    SetFontProfile(profile);
                    _fontReport = null;
                    _fontPopulationStatus = string.Empty;
                    Selection.activeObject = profile;
                    _status = $"Created {path}";
                });
        }

        private void CreateDynamicFontAsset()
        {
            string sourceName = _fontProfile.DynamicSourceFont != null
                ? _fontProfile.DynamicSourceFont.name
                : "Localization";
            string path = EditorUtility.SaveFilePanelInProject(
                "Create Dynamic TMP Font Asset",
                sourceName + " SDF Dynamic",
                "asset",
                "Choose where to save the development font asset.");
            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            ExecuteFontAction(
                () =>
                {
                    TMP_FontAsset created =
                        LocalizationFontCoverageUtility
                            .CreateDynamicFontAsset(_fontProfile, path);
                    using (SerializedObject profileObject =
                           new SerializedObject(_fontProfile))
                    {
                        SerializedProperty fallbacks =
                            profileObject.FindProperty("fallbackFonts");
                        bool exists = false;
                        for (int index = 0;
                             index < fallbacks.arraySize;
                             index++)
                        {
                            if (fallbacks.GetArrayElementAtIndex(index)
                                    .objectReferenceValue == created)
                            {
                                exists = true;
                                break;
                            }
                        }
                        if (!exists)
                        {
                            int index = fallbacks.arraySize;
                            fallbacks.InsertArrayElementAtIndex(index);
                            fallbacks.GetArrayElementAtIndex(index)
                                .objectReferenceValue = created;
                            profileObject.ApplyModifiedProperties();
                        }
                    }
                    _fontReport = null;
                    _fontPopulationStatus = string.Empty;
                    Selection.activeObject = created;
                    _status = $"Created {path} and added it to the profile.";
                });
        }

        private void ExportFontCharacterSet()
        {
            string path = EditorUtility.SaveFilePanel(
                "Export Localization Character Set",
                Application.dataPath,
                "LocalizationCharacterSet",
                "txt");
            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            ExecuteFontAction(
                () =>
                {
                    File.WriteAllText(
                        path,
                        LocalizationFontCoverageUtility.BuildCharacterSet(
                            _fontProfile),
                        new UTF8Encoding(false));
                    _status = $"Exported character set to {path}";
                });
        }

        private void DrawFontCoverageReport()
        {
            EnsureFontCoverageRows();
            if (_fontReport == null)
            {
                return;
            }

            EditorGUILayout.Space(5f);
            if (!_fontReport.FallbacksApplied)
            {
                EditorGUILayout.HelpBox(
                    "The profile fallback list has not been fully applied " +
                    "to the primary TMP font. Coverage below describes the " +
                    "planned chain, not the current runtime chain.",
                    MessageType.Warning);
            }

            EditorUiLayout.DrawSectionHeader("Language Coverage");
            for (int index = 0; index < _fontCoverageRows.Count; index++)
            {
                FontCoverageRowSnapshot row = _fontCoverageRows[index];
                if (EditorUiList.SelectableRow(
                        row.Primary,
                        row.Secondary,
                        row.Badge,
                        index == _selectedFontCoverageIndex))
                {
                    _selectedFontCoverageIndex = index;
                }
            }

            if (_selectedFontCoverageIndex < 0 ||
                _selectedFontCoverageIndex >= _fontCoverageRows.Count)
            {
                return;
            }

            FontCoverageRowSnapshot selected =
                _fontCoverageRows[_selectedFontCoverageIndex];
            if (selected.IsReady)
            {
                return;
            }

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorUiLayout.DrawSectionHeader("Missing Glyph Details");
                EditorGUILayout.SelectableLabel(
                    selected.MissingCodePoints.text,
                    EditorStyles.wordWrappedMiniLabel,
                    ReportDetailOptions);
                if (!string.IsNullOrEmpty(selected.AffectedKeys.text))
                {
                    EditorGUILayout.LabelField(
                        selected.AffectedKeys,
                        EditorStyles.wordWrappedMiniLabel);
                }
                EditorGUILayout.LabelField(
                    selected.Guidance,
                    EditorStyles.wordWrappedMiniLabel);
            }
        }

        private void EnsureFontCoverageRows()
        {
            if (ReferenceEquals(_cachedFontReport, _fontReport))
            {
                return;
            }

            _cachedFontReport = _fontReport;
            _fontCoverageRows.Clear();
            _selectedFontCoverageIndex = -1;
            if (_fontReport == null)
            {
                return;
            }

            bool hasDynamicFonts =
                LocalizationFontCoverageUtility.HasDynamicFonts(_fontProfile);
            for (int index = 0;
                 index < _fontReport.Locales.Count;
                 index++)
            {
                LocalizationFontCoverageLocaleResult locale =
                    _fontReport.Locales[index];
                _fontCoverageRows.Add(
                    new FontCoverageRowSnapshot(
                        locale,
                        hasDynamicFonts));
            }

            if (_fontCoverageRows.Count > 0)
            {
                _selectedFontCoverageIndex = 0;
            }
        }

        private void DrawFontChainSummary()
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField(
                    "Configured Font Chain",
                    EditorStyles.boldLabel);
                DrawFontModeRow("Primary", _fontProfile.PrimaryFont);
                for (int index = 0;
                     index < _fontProfile.FallbackFonts.Count;
                     index++)
                {
                    DrawFontModeRow(
                        $"Fallback {index + 1}",
                        _fontProfile.FallbackFonts[index]);
                }
            }
        }

        private static void DrawFontModeRow(
            string role,
            TMP_FontAsset font)
        {
            string name = font != null ? font.name : "None";
            string mode =
                LocalizationFontCoverageUtility.GetPopulationMode(font);
            EditorGUILayout.LabelField(
                role,
                $"{name} · {mode}",
                EditorStyles.miniLabel);
        }

        private static string BuildFontPopulationStatus(
            LocalizationFontPopulationResult result)
        {
            if (result.AddedGlyphCount > 0)
            {
                return
                    $"Checked {result.UniqueCharacterCount} unique " +
                    $"characters and added {result.AddedGlyphCount} glyphs " +
                    "to Dynamic font assets: " +
                    string.Join(", ", result.ChangedFontNames) + ".";
            }

            return
                $"Checked {result.UniqueCharacterCount} unique characters. " +
                "No duplicate glyphs were added; Dynamic fonts were already " +
                "up to date or the configured chain is Static.";
        }

        private void ExecuteFontAction(Action action)
        {
            try
            {
                action();
                Repaint();
            }
            catch (Exception exception)
            {
                _status = exception.Message;
                Debug.LogException(exception);
            }
        }

        private string GetCredentialStatus()
        {
            if (!string.IsNullOrEmpty(_sessionApiKey))
            {
                return "Ready · Session";
            }

            return !string.IsNullOrEmpty(_environmentApiKey)
                ? "Ready · Environment"
                : "Not configured";
        }

        private void DrawCsvPreview()
        {
            if (_csvPreview == null)
            {
                return;
            }

            if (_csvPreview.Changes.Count == 0)
            {
                DrawIssues(_csvPreview.Issues);
                if (_csvPreview.Issues.Count == 0)
                {
                    EditorGUILayout.HelpBox(
                        "CSV matches current localization data.",
                        MessageType.Info);
                }
                if (EditorUiLayout.CompactButton(
                        "Discard Preview",
                        112f))
                {
                    _csvPreview = null;
                    ResetCsvSelectionCache();
                }
                return;
            }

            EnsureCsvSelectionCache();
            EditorGUILayout.HelpBox(
                _csvSelectionSummaryContent.text,
                _cachedCsvSelectionValid
                    ? MessageType.Info
                    : MessageType.Error);
            DrawIssues(_cachedCsvSelectionIssues);

            DrawCsvChanges();

            if (EditorGUIUtility.currentViewWidth < 480f)
            {
                DrawSelectAllCsvAction(true);
                DrawApplyCsvAction(true);
                DrawDiscardCsvAction(true);
            }
            else
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    DrawSelectAllCsvAction(false);
                    DrawApplyCsvAction(false);
                    DrawDiscardCsvAction(false);
                }
            }
        }

        private void DrawSelectAllCsvAction(bool expand)
        {
            using (new EditorGUI.DisabledScope(
                       _cachedCsvExcludedCount == 0))
            {
                bool clicked = expand
                    ? GUILayout.Button(
                        SelectAllCsvActionContent,
                        FullWidthActionOptions)
                    : EditorUiLayout.CompactButton(
                        SelectAllCsvActionContent,
                        EditorUiMetrics.StandardActionWidth);
                if (clicked)
                {
                    _csvPreview.ResetExclusions();
                    InvalidateCsvSelectionCache();
                }
            }
        }

        private void DrawApplyCsvAction(bool expand)
        {
            using (new EditorGUI.DisabledScope(
                       !_cachedCsvSelectionValid ||
                       _cachedCsvIncludedCount == 0))
            {
                bool clicked = expand
                    ? GUILayout.Button(
                        ApplyCsvActionContent,
                        FullWidthActionOptions)
                    : EditorUiLayout.CompactButton(
                        ApplyCsvActionContent,
                        EditorUiMetrics.StandardActionWidth);
                if (clicked)
                {
                    _document = _cachedCsvSelectedDocument;
                    _csvPreview = null;
                    ResetCsvSelectionCache();
                    MarkDocumentChanged(true);
                    _status =
                        "All selected CSV changes applied in memory.";
                }
            }
        }

        private void DrawDiscardCsvAction(bool expand)
        {
            bool clicked = expand
                ? GUILayout.Button(
                    DiscardCsvActionContent,
                    FullWidthActionOptions)
                : EditorUiLayout.CompactButton(
                    DiscardCsvActionContent,
                    EditorUiMetrics.StandardActionWidth);
            if (clicked)
            {
                _csvPreview = null;
                ResetCsvSelectionCache();
            }
        }

        private void EnsureCsvSelectionCache()
        {
            if (_csvPreview == null || _document == null)
            {
                ResetCsvSelectionCache();
                return;
            }

            if (_cachedCsvPreview == _csvPreview &&
                _cachedCsvSourceDocument == _document &&
                _cachedCsvDocumentRevision == _document.Revision &&
                _cachedCsvSelectionGeneration == _csvSelectionGeneration)
            {
                return;
            }

            _cachedCsvSelectionValid =
                _csvPreview.TryBuildSelectedDocument(
                    _document,
                    out _cachedCsvSelectedDocument,
                    out _cachedCsvSelectionIssues);
            _cachedCsvAddedValues = _csvPreview.GetCount(
                LocalizationCsvChangeKind.Add);
            _cachedCsvUpdatedValues = _csvPreview.GetCount(
                LocalizationCsvChangeKind.Update);
            _cachedCsvIncludedCount = _csvPreview.IncludedCount;
            _cachedCsvExcludedCount = _csvPreview.ExcludedCount;
            int addedLocaleCount = _csvPreview.GetAddedLocaleCount();
            int addedKeyCount = _csvPreview.GetAddedKeyCount();
            _csvSelectionSummaryContent.text =
                $"Selected: {addedLocaleCount} locales, " +
                $"{addedKeyCount} keys, " +
                $"{_cachedCsvAddedValues} values added, " +
                $"{_cachedCsvUpdatedValues} values updated. " +
                $"Excluded: {_cachedCsvExcludedCount}.";
            _cachedCsvPreview = _csvPreview;
            _cachedCsvSourceDocument = _document;
            _cachedCsvDocumentRevision = _document.Revision;
            _cachedCsvSelectionGeneration = _csvSelectionGeneration;
            RebuildCsvChangeRows();
        }

        private void InvalidateCsvSelectionCache()
        {
            _csvSelectionGeneration++;
            _cachedCsvSelectionGeneration = -1;
        }

        private void ResetCsvSelectionCache()
        {
            _cachedCsvPreview = null;
            _cachedCsvSourceDocument = null;
            _cachedCsvSelectedDocument = null;
            _cachedCsvSelectionIssues.Clear();
            _cachedCsvDocumentRevision = -1;
            _cachedCsvSelectionGeneration = -1;
            _cachedCsvAddedValues = 0;
            _cachedCsvUpdatedValues = 0;
            _cachedCsvIncludedCount = 0;
            _cachedCsvExcludedCount = 0;
            _cachedCsvSelectionValid = false;
            _csvSelectionSummaryContent.text = string.Empty;
            _csvChangeRows.Clear();
            _selectedCsvChange = null;
        }

        private void DrawCsvChanges()
        {
            if (_csvChangeRows.Count == 0)
            {
                return;
            }

            EditorGUILayout.Space(5f);
            EditorUiLayout.DrawSectionHeader("Selected Changes");

            for (int index = 0; index < _csvChangeRows.Count; index++)
            {
                CsvChangeRowSnapshot row = _csvChangeRows[index];
                if (EditorUiList.SelectableRow(
                        row.Primary,
                        row.Secondary,
                        row.Badge,
                        row.Change == _selectedCsvChange))
                {
                    _selectedCsvChange = row.Change;
                }
            }

            CsvChangeRowSnapshot selected = FindSelectedCsvChangeRow();
            if (selected == null)
            {
                return;
            }

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorUiLayout.DrawSectionHeader("Change Details");
                if (!string.IsNullOrEmpty(selected.Before.text))
                {
                    EditorGUILayout.LabelField(
                        selected.Before,
                        EditorStyles.wordWrappedMiniLabel);
                }
                EditorGUILayout.LabelField(
                    selected.After,
                    EditorStyles.wordWrappedMiniLabel);
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.FlexibleSpace();
                    if (EditorUiLayout.CompactButton(
                            ExcludeCsvChangeContent,
                            44f))
                    {
                        selected.Change.Included = false;
                        InvalidateCsvSelectionCache();
                        _status =
                            $"Excluded CSV change " +
                            $"'{selected.Change.Locale}:" +
                            $"{selected.Change.Key}'.";
                    }
                }
            }
        }

        private void RebuildCsvChangeRows()
        {
            LocalizationCsvChange previousSelection = _selectedCsvChange;
            _csvChangeRows.Clear();
            for (int index = 0;
                 index < _csvPreview.Changes.Count;
                 index++)
            {
                LocalizationCsvChange change = _csvPreview.Changes[index];
                if (change.Included)
                {
                    _csvChangeRows.Add(new CsvChangeRowSnapshot(change));
                }
            }

            _selectedCsvChange = previousSelection != null &&
                                 previousSelection.Included
                ? previousSelection
                : _csvChangeRows.Count > 0
                    ? _csvChangeRows[0].Change
                    : null;
        }

        private CsvChangeRowSnapshot FindSelectedCsvChangeRow()
        {
            for (int index = 0; index < _csvChangeRows.Count; index++)
            {
                if (_csvChangeRows[index].Change == _selectedCsvChange)
                {
                    return _csvChangeRows[index];
                }
            }

            return null;
        }

        private void DrawTranslationPreview()
        {
            EnsureTranslationRows();
            EditorGUILayout.HelpBox(
                _translationPreviewSummaryContent.text,
                _translationPreview.Issues.Count == 0
                    ? MessageType.Info
                    : MessageType.Warning);
            DrawIssues(_translationPreview.Issues);

            for (int index = 0; index < _translationRows.Count; index++)
            {
                TranslationRowSnapshot row = _translationRows[index];
                if (EditorUiList.SelectableRow(
                        row.Primary,
                        row.Secondary,
                        null,
                        index == _selectedTranslationIndex))
                {
                    _selectedTranslationIndex = index;
                }
            }

            if (_selectedTranslationIndex >= 0 &&
                _selectedTranslationIndex < _translationRows.Count)
            {
                using (new EditorGUILayout.VerticalScope(
                           EditorStyles.helpBox))
                {
                    EditorUiLayout.DrawSectionHeader("Translation Details");
                    EditorGUILayout.LabelField(
                        _translationRows[_selectedTranslationIndex].Value,
                        EditorStyles.wordWrappedLabel);
                }
            }

            if (EditorGUIUtility.currentViewWidth < 320f)
            {
                using (new EditorGUI.DisabledScope(
                           _translationRows.Count == 0))
                {
                    if (EditorUiLayout.CompactButton(
                            "Apply",
                            EditorUiMetrics.StandardActionWidth,
                            "Apply the translation preview."))
                    {
                        ApplyTranslationPreview();
                    }
                }
                    if (EditorUiLayout.CompactButton(
                            "Discard",
                            EditorUiMetrics.StandardActionWidth,
                            "Discard the translation preview."))
                {
                    ClearTranslationPreview();
                }
                return;
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(
                           _translationRows.Count == 0))
                {
                    if (EditorUiLayout.CompactButton(
                            "Apply",
                            EditorUiMetrics.StandardActionWidth,
                            "Apply the translation preview."))
                    {
                        ApplyTranslationPreview();
                    }
                }
                if (EditorUiLayout.CompactButton(
                        "Discard",
                        EditorUiMetrics.StandardActionWidth,
                        "Discard the translation preview."))
                {
                    ClearTranslationPreview();
                }
            }
        }

        private void EnsureTranslationRows()
        {
            if (ReferenceEquals(
                    _cachedTranslationPreview,
                    _translationPreview))
            {
                return;
            }

            _cachedTranslationPreview = _translationPreview;
            _translationRows.Clear();
            _selectedTranslationIndex = -1;
            if (_translationPreview == null)
            {
                _translationPreviewSummaryContent.text = string.Empty;
                return;
            }

            _translationPreviewSummaryContent.text =
                $"Translation preview: " +
                $"{_translationPreview.Changes.Count} changes from " +
                $"{_translationPreview.SourceCharacters} source characters.";
            for (int index = 0;
                 index < _translationPreview.Changes.Count;
                 index++)
            {
                _translationRows.Add(
                    new TranslationRowSnapshot(
                        _translationPreview.Changes[index]));
            }

            if (_translationRows.Count > 0)
            {
                _selectedTranslationIndex = 0;
            }
        }

        private void DrawFooter()
        {
            EditorGUILayout.Space(4f);
            UpdateStatusContent();
            if (EditorGUIUtility.currentViewWidth < 480f)
            {
                using (new EditorGUILayout.VerticalScope(
                           EditorStyles.helpBox))
                {
                    EditorGUILayout.LabelField(
                        _statusContent,
                        EditorUiStyles.Status);
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        GUILayout.FlexibleSpace();
                        DrawFooterActions();
                    }
                }
                return;
            }

            using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField(
                    _statusContent,
                    EditorUiStyles.Status);
                GUILayout.FlexibleSpace();
                DrawFooterActions();
            }
        }

        private void DrawFooterActions()
        {
            using (new EditorGUI.DisabledScope(
                       _document == null || IsEditorBusy()))
            {
                if (EditorUiLayout.CompactButton(
                        "Validate",
                        EditorUiMetrics.StandardActionWidth,
                        "Validate the localization document."))
                {
                    Execute(
                        () =>
                        {
                            LocalizationConfigEditorUtility
                                .ValidateDocument(_document);
                            _status = "Localization document is valid.";
                        },
                        false);
                }

                using (new EditorGUI.DisabledScope(!hasUnsavedChanges))
                {
                    if (EditorUiLayout.CompactButton(
                            "Save",
                            EditorUiMetrics.StandardActionWidth,
                            "Save localization changes."))
                    {
                        TrySaveDocument();
                    }
                }
            }
        }

        private void UpdateStatusContent()
        {
            if (string.Equals(
                    _statusContentSource,
                    _status,
                    StringComparison.Ordinal) &&
                _statusContentWasDirty == hasUnsavedChanges)
            {
                return;
            }

            _statusContentSource = _status;
            _statusContentWasDirty = hasUnsavedChanges;
            string visibleStatus = _status;
            if (!string.IsNullOrEmpty(_status) &&
                _status.StartsWith(
                    LoadedStatusPrefix,
                    StringComparison.Ordinal))
            {
                string path = _status.Substring(LoadedStatusPrefix.Length);
                string assetName = Path.GetFileNameWithoutExtension(path);
                if (!string.IsNullOrEmpty(assetName))
                {
                    visibleStatus = LoadedStatusPrefix + assetName;
                }
            }

            _statusContent.text = hasUnsavedChanges
                ? "* " + visibleStatus
                : visibleStatus;
            _statusContent.tooltip = _status;
        }

        private void SelectConfig(LocalizationConfig config)
        {
            CancelDocumentRefresh();
            ResetSelectedKeyRename();
            SaveEditorState();
            _translationGeneration++;
            _isTranslating = false;
            _config = config;
            LocalizationConfigEditorUtility.SetActiveConfig(config);
            _document = config == null
                ? null
                : LocalizationConfigEditorUtility.ReadDocument(config);
            _savedDocument = _document?.Clone();
            _csvPreview = null;
            ResetCsvSelectionCache();
            ClearTranslationPreview();
            SetFontProfile(LocalizationFontCoverageUtility.FindProfile(config));
            _fontReport = null;
            hasUnsavedChanges = false;
            _status = config == null
                ? "Select or create a LocalizationConfig."
                : $"Loaded {AssetDatabase.GetAssetPath(config)}";

            if (_document != null)
            {
                _translationSource = _document.FallbackLocale;
                LoadEditorState();
                ReconcileEditorState();
            }
            else
            {
                RebuildLocaleList();
                RebuildLocaleValueRows();
                RefreshTranslationEstimate();
            }
            Repaint();
        }

        private void CreateConfig()
        {
            if (!CanLeaveCurrentDocument())
            {
                return;
            }

            string path = EditorUtility.SaveFilePanelInProject(
                "Create Localization Config",
                "LocalizationConfig",
                "asset",
                "Choose where to save the localization config.");
            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            Execute(
                () => SelectConfig(
                    LocalizationConfigEditorUtility.CreateConfig(path)),
                false);
        }

        private void AddLocale(string requestedLocale)
        {
            Execute(
                () =>
                {
                    string locale = requestedLocale?.Trim();
                    if (string.IsNullOrEmpty(locale) ||
                        _document.FindLocale(locale) != null)
                    {
                        throw new InvalidOperationException(
                            "New locale must be non-empty and unique.");
                    }

                    LocalizationEditorLocale added =
                        new LocalizationEditorLocale { Locale = locale };
                    _document.Locales.Add(added);
                    _customLocale = string.Empty;
                    _status = $"Locale '{locale}' added in memory.";
                });
        }

        private void RemoveLocale(LocalizationEditorLocale locale)
        {
            if (_document.Locales.Count <= 1)
            {
                _status = "At least one locale is required.";
                return;
            }
            if (string.Equals(
                    locale.Locale,
                    _document.FallbackLocale,
                    StringComparison.OrdinalIgnoreCase))
            {
                _status =
                    "Choose another fallback locale before removing the " +
                    "current fallback.";
                return;
            }
            if (!EditorUtility.DisplayDialog(
                    "Remove Locale",
                    $"Remove '{locale.Locale}' and all of its values?",
                    "Remove",
                    "Cancel"))
            {
                return;
            }

            Execute(
                () =>
                {
                    string removed = locale.Locale;
                    _document.Locales.Remove(locale);
                    if (string.Equals(
                            removed,
                            _document.DefaultLocale,
                            StringComparison.OrdinalIgnoreCase))
                    {
                        _document.DefaultLocale = _document.FallbackLocale;
                    }
                    if (string.Equals(
                            removed,
                            _translationSource,
                            StringComparison.OrdinalIgnoreCase))
                    {
                        _translationSource = _document.FallbackLocale;
                    }
                    _status = $"Locale '{removed}' removed in memory.";
                });
        }

        private void AddKey()
        {
            Execute(
                () =>
                {
                    string key = _newKey?.Trim();
                    if (string.IsNullOrEmpty(key))
                    {
                        throw new InvalidOperationException(
                            "Localization key cannot be empty.");
                    }
                    if (_document.ContainsKey(key))
                    {
                        throw new InvalidOperationException(
                            $"Key '{key}' already exists.");
                    }

                    LocalizationEditorLocale fallback =
                        _document.FindLocale(_document.FallbackLocale);
                    fallback.Entries.Add(
                        new LocalizationEditorEntry
                        {
                            Key = key,
                            Value = string.Empty
                        });
                    _newKey = string.Empty;
                    SelectKey(key);
                    _status = $"Key '{key}' added to the fallback locale.";
                });
        }

        private void SelectKey(string key)
        {
            string nextKey = key ?? string.Empty;
            bool selectionChanged = !string.Equals(
                _selectedKey,
                nextKey,
                StringComparison.Ordinal);
            if (selectionChanged)
            {
                ResetSelectedKeyRename();
                CancelActiveTranslation(
                    "Selected localization key changed.");
            }

            _selectedKey = nextKey;
            if (!_isRenamingSelectedKey)
            {
                _renamedKey = _selectedKey;
            }
            _keyDetailScroll = Vector2.zero;
            RebuildLocaleValueRows();
            if (!string.Equals(
                    _translationPreviewKey,
                    _selectedKey,
                    StringComparison.Ordinal))
            {
                ClearTranslationPreview();
            }
        }

        private void RenameSelectedKey()
        {
            string requested = _renamedKey?.Trim();
            if (string.IsNullOrEmpty(requested))
            {
                _status = "Localization key cannot be empty.";
                FocusSelectedKeyRename();
                return;
            }

            if (string.Equals(
                    requested,
                    _selectedKey,
                    StringComparison.Ordinal))
            {
                CancelSelectedKeyRename();
                _status = "Localization key was not changed.";
                return;
            }

            if (_document.ContainsKey(requested))
            {
                _status = $"Key '{requested}' already exists.";
                FocusSelectedKeyRename();
                return;
            }

            if (!EditorUtility.DisplayDialog(
                    "Rename Localization Key",
                    "Serialized Inspector fields store the selected key " +
                    "value and are not rewritten automatically. Rename " +
                    $"'{_selectedKey}' to '{requested}' anyway? Invalid " +
                    "references will be highlighted in their Inspectors.",
                    "Rename",
                    "Cancel"))
            {
                FocusSelectedKeyRename();
                return;
            }

            Execute(
                () =>
                {
                    string next = requested;
                    if (string.IsNullOrEmpty(next))
                    {
                        throw new InvalidOperationException(
                            "Localization key cannot be empty.");
                    }
                    if (_document.ContainsKey(next) &&
                        !string.Equals(
                            next,
                            _selectedKey,
                            StringComparison.Ordinal))
                    {
                        throw new InvalidOperationException(
                            $"Key '{next}' already exists.");
                    }

                    string previous = _selectedKey;
                    for (int localeIndex = 0;
                         localeIndex < _document.Locales.Count;
                         localeIndex++)
                    {
                        LocalizationEditorEntry entry =
                            _document.Locales[localeIndex]
                                .FindEntry(previous);
                        if (entry != null)
                        {
                            entry.Key = next;
                        }
                    }
                    SelectKey(next);
                    _status = $"Key '{previous}' renamed to '{next}'.";
                });
        }

        private void RemoveSelectedKey()
        {
            if (!EditorUtility.DisplayDialog(
                    "Remove Localization Key",
                    $"Remove '{_selectedKey}' from every language? " +
                    "Serialized Inspector references are not removed and " +
                    "will be highlighted as missing.",
                    "Remove",
                    "Cancel"))
            {
                return;
            }

            string removed = _selectedKey;
            for (int localeIndex = 0;
                 localeIndex < _document.Locales.Count;
                 localeIndex++)
            {
                LocalizationEditorLocale locale =
                    _document.Locales[localeIndex];
                LocalizationEditorEntry entry = locale.FindEntry(removed);
                if (entry != null)
                {
                    locale.Entries.Remove(entry);
                }
            }
            SelectKey(string.Empty);
            _status = $"Key '{removed}' removed from every language.";
            MarkDocumentChanged();
        }

        private void ExportCsv()
        {
            string path = EditorUtility.SaveFilePanel(
                "Export Localization CSV",
                Application.dataPath,
                "localization.csv",
                "csv");
            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            Execute(
                () =>
                {
                    LocalizationCsvUtility.Export(path, _document);
                    _status = $"CSV exported to {path}";
                },
                false);
        }

        private void PreviewCsvImport()
        {
            string path = EditorUtility.OpenFilePanel(
                "Import Localization CSV",
                Application.dataPath,
                "csv");
            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            Execute(
                () =>
                {
                    _csvPreview = LocalizationCsvUtility.CreateImportPreview(
                        path,
                        _document,
                        _csvPolicy);
                    InvalidateCsvSelectionCache();
                    _status = "CSV import preview is ready.";
                },
                false);
        }

        private async void TranslateSelectedKeyAsync()
        {
            int generation = ++_translationGeneration;
            LocalizationConfig requestConfig = _config;
            LocalizationEditorDocument requestDocument = _document;
            int requestRevision = requestDocument.Revision;
            string requestKey = _selectedKey;
            string requestSource = _translationSource;
            string requestApiKey = EffectiveApiKey;
            string requestSourceValue =
                requestDocument.FindLocale(requestSource)
                    ?.FindEntry(requestKey)?.Value ?? string.Empty;
            _isTranslating = true;
            ClearTranslationPreview();
            _status = $"Translating '{requestKey}'...";
            Repaint();

            try
            {
                List<string> targets = new List<string>();
                for (int index = 0;
                     index < requestDocument.Locales.Count;
                     index++)
                {
                    string locale = requestDocument.Locales[index].Locale;
                    if (!string.Equals(
                            locale,
                            requestSource,
                            StringComparison.OrdinalIgnoreCase))
                    {
                        targets.Add(locale);
                    }
                }

                LocalizationTranslationPreview preview =
                    await GoogleCloudTranslationClient.TranslateAsync(
                        requestDocument.Clone(),
                        requestSource,
                        targets,
                        requestApiKey,
                        true,
                        requestKey);
                string currentSourceValue =
                    _document?.FindLocale(requestSource)
                        ?.FindEntry(requestKey)?.Value ?? string.Empty;
                if (this == null ||
                    generation != _translationGeneration ||
                    requestConfig != _config ||
                    requestDocument != _document ||
                    requestRevision != requestDocument.Revision ||
                    !string.Equals(
                        requestKey,
                        _selectedKey,
                        StringComparison.Ordinal) ||
                    !string.Equals(
                        requestSource,
                        _translationSource,
                        StringComparison.OrdinalIgnoreCase) ||
                    !string.Equals(
                        requestSourceValue,
                        currentSourceValue,
                        StringComparison.Ordinal) ||
                    !string.Equals(
                        requestApiKey,
                        EffectiveApiKey,
                        StringComparison.Ordinal))
                {
                    if (this != null &&
                        generation == _translationGeneration)
                    {
                        _status =
                            "Translation result ignored because the source " +
                            "or credentials changed.";
                    }
                    return;
                }

                _translationPreview = preview;
                _translationPreviewKey = requestKey;
                _status = "Translation preview is ready.";
            }
            catch (Exception exception)
            {
                if (generation == _translationGeneration)
                {
                    _status = exception.Message;
                    Debug.LogException(exception);
                }
            }
            finally
            {
                if (generation == _translationGeneration)
                {
                    _isTranslating = false;
                    Repaint();
                }
            }
        }

        private void ApplyTranslationPreview()
        {
            if (_translationPreview == null)
            {
                return;
            }

            int appliedCount = 0;
            int skippedCount = 0;
            for (int index = 0;
                 index < _translationPreview.Changes.Count;
                 index++)
            {
                LocalizationTranslationChange change =
                    _translationPreview.Changes[index];
                LocalizationEditorLocale locale =
                    _document.FindLocale(change.TargetLocale);
                if (locale == null)
                {
                    skippedCount++;
                    continue;
                }
                LocalizationEditorEntry entry = locale.FindEntry(change.Key);
                if (entry == null)
                {
                    locale.Entries.Add(
                        new LocalizationEditorEntry
                        {
                            Key = change.Key,
                            Value = change.TranslatedValue
                        });
                    appliedCount++;
                }
                else if (string.IsNullOrEmpty(entry.Value))
                {
                    entry.Value = change.TranslatedValue;
                    appliedCount++;
                }
                else
                {
                    skippedCount++;
                }
            }
            ClearTranslationPreview();
            _status = skippedCount == 0
                ? $"Applied {appliedCount} translated values in memory."
                : $"Applied {appliedCount} translated values; skipped " +
                  $"{skippedCount} values that are no longer empty.";
            MarkDocumentChanged();
        }

        private void ClearTranslationPreview()
        {
            _translationPreview = null;
            _translationPreviewKey = string.Empty;
            _cachedTranslationPreview = null;
            _translationRows.Clear();
            _selectedTranslationIndex = -1;
            _translationPreviewSummaryContent.text = string.Empty;
        }

        private void GetTranslationEstimate(
            string key,
            out int stringCount,
            out int characterCount)
        {
            stringCount = 0;
            characterCount = 0;
            LocalizationEditorLocale source =
                _document.FindLocale(_translationSource);
            if (source == null)
            {
                return;
            }

            for (int targetIndex = 0;
                 targetIndex < _document.Locales.Count;
                 targetIndex++)
            {
                LocalizationEditorLocale target =
                    _document.Locales[targetIndex];
                if (string.Equals(
                        target.Locale,
                        source.Locale,
                        StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                for (int index = 0; index < source.Entries.Count; index++)
                {
                    LocalizationEditorEntry sourceEntry = source.Entries[index];
                    if ((!string.IsNullOrEmpty(key) &&
                         !string.Equals(
                             key,
                             sourceEntry.Key,
                             StringComparison.Ordinal)) ||
                        string.IsNullOrEmpty(sourceEntry.Value))
                    {
                        continue;
                    }

                    LocalizationEditorEntry targetEntry =
                        target.FindEntry(sourceEntry.Key);
                    if (targetEntry != null &&
                        !string.IsNullOrEmpty(targetEntry.Value))
                    {
                        continue;
                    }

                    stringCount++;
                    characterCount += sourceEntry.Value.Length;
                }
            }
        }

        private bool TrySaveDocument()
        {
            if (_config == null || _document == null)
            {
                return true;
            }

            try
            {
                LocalizationConfigEditorUtility.ApplyDocument(
                    _config,
                    _document,
                    "Update Localization",
                    true);
                _savedDocument = _document.Clone();
                hasUnsavedChanges = false;
                _status = "Localization asset saved.";
                return true;
            }
            catch (Exception exception)
            {
                _status = exception.Message;
                Debug.LogException(exception);
                Repaint();
                return false;
            }
        }

        private bool CanLeaveCurrentDocument()
        {
            RefreshDirtyState();
            if (!hasUnsavedChanges)
            {
                return true;
            }

            int result = EditorUtility.DisplayDialogComplex(
                "Unsaved Localization Changes",
                "Save changes before leaving this LocalizationConfig?",
                "Save",
                "Cancel",
                "Discard");
            if (result == 0)
            {
                return TrySaveDocument();
            }
            if (result == 2)
            {
                hasUnsavedChanges = false;
                return true;
            }
            return false;
        }

        private void RefreshDirtyState()
        {
            hasUnsavedChanges = _document != null &&
                                _savedDocument != null &&
                                !_document.ContentEquals(_savedDocument);
        }

        private void ReconcileEditorState()
        {
            RebuildLocaleList();
            RebuildKeyRows();
            if (_localeNames.Length == 0)
            {
                return;
            }

            if (_document.FindLocale(_translationSource) == null)
            {
                _translationSource = _document.FallbackLocale;
            }

            List<string> keys = _document.GetAllKeys();
            if (keys.Count == 0)
            {
                SelectKey(string.Empty);
            }
            else if (!keys.Contains(_selectedKey))
            {
                SelectKey(keys[0]);
            }
            else
            {
                if (!_isRenamingSelectedKey)
                {
                    _renamedKey = _selectedKey;
                }
            }

            RebuildLocaleValueRows();
            RefreshTranslationEstimate();
        }

        private void LoadEditorState()
        {
            string prefix = GetStateKeyPrefix();
            _selectedTab = (ManagerTab)Mathf.Clamp(
                EditorPrefs.GetInt(prefix + "Tab", 0),
                0,
                3);
            _selectedKey = EditorPrefs.GetString(
                prefix + "SelectedKey",
                string.Empty);
            _filter = EditorPrefs.GetString(prefix + "Filter", string.Empty);
            _translationSource = EditorPrefs.GetString(
                prefix + "Source",
                _document.FallbackLocale);
            _showGoogleCredentials = EditorPrefs.GetBool(
                prefix + "GoogleCredentials",
                string.IsNullOrEmpty(EffectiveApiKey));
        }

        private void SaveEditorState()
        {
            if (_config == null)
            {
                return;
            }

            string prefix = GetStateKeyPrefix();
            EditorPrefs.SetInt(prefix + "Tab", (int)_selectedTab);
            EditorPrefs.SetString(
                prefix + "SelectedKey",
                _selectedKey ?? string.Empty);
            EditorPrefs.SetString(prefix + "Filter", _filter ?? string.Empty);
            EditorPrefs.SetString(
                prefix + "Source",
                _translationSource ?? string.Empty);
            EditorPrefs.SetBool(
                prefix + "GoogleCredentials",
                _showGoogleCredentials);
        }

        private string GetStateKeyPrefix()
        {
            string path = AssetDatabase.GetAssetPath(_config);
            string guid = AssetDatabase.AssetPathToGUID(path);
            return StatePrefix + guid + ".";
        }

        private int FindLocaleIndex(string locale)
        {
            for (int index = 0; index < _document.Locales.Count; index++)
            {
                if (string.Equals(
                        _document.Locales[index].Locale,
                        locale,
                        StringComparison.OrdinalIgnoreCase))
                {
                    return index;
                }
            }
            return -1;
        }

        private static string GetLocaleDisplayName(string locale)
        {
            try
            {
                return CultureInfo.GetCultureInfo(locale).DisplayName;
            }
            catch (CultureNotFoundException)
            {
                return "Custom locale";
            }
        }

        private static bool IsKnownCulture(string locale)
        {
            try
            {
                CultureInfo.GetCultureInfo(locale);
                return true;
            }
            catch (CultureNotFoundException)
            {
                return false;
            }
        }

        private static void DrawIssues(IReadOnlyList<string> issues)
        {
            for (int index = 0; index < issues.Count; index++)
            {
                EditorGUILayout.HelpBox(issues[index], MessageType.Error);
            }
        }

        private void Execute(
            Action action,
            bool markDocumentChanged = true)
        {
            try
            {
                action();
                if (markDocumentChanged)
                {
                    MarkDocumentChanged();
                }
                else
                {
                    Repaint();
                }
            }
            catch (Exception exception)
            {
                _status = exception.Message;
                Debug.LogException(exception);
            }
        }

        private void MarkDocumentChanged(bool reconcileEditorState = false)
        {
            CancelDocumentRefresh();
            CancelActiveTranslation(
                "Localization data changed during translation.");
            if (_document != null)
            {
                _document.Touch();
                _localeNames = _document.GetLocaleNames();
                if (reconcileEditorState)
                {
                    ReconcileEditorState();
                }
                else
                {
                    RebuildKeyRows();
                }
            }

            RefreshDirtyState();
            Repaint();
        }

        private void ScheduleDocumentRefresh()
        {
            if (_document == null)
            {
                return;
            }

            CancelActiveTranslation(
                "Localization data changed during translation.");
            _document.Touch();
            hasUnsavedChanges = true;
            _documentRefreshDueTime =
                EditorApplication.timeSinceStartup +
                DocumentRefreshDebounceSeconds;
            if (_documentRefreshScheduled)
            {
                return;
            }

            _documentRefreshScheduled = true;
            EditorApplication.update += RefreshDocumentWhenDue;
        }

        private void CancelActiveTranslation(string reason)
        {
            if (!_isTranslating)
            {
                return;
            }

            _translationGeneration++;
            _isTranslating = false;
            _status = reason;
        }

        private void RefreshDocumentWhenDue()
        {
            if (EditorApplication.timeSinceStartup <
                _documentRefreshDueTime)
            {
                return;
            }

            CancelDocumentRefresh();
            RebuildKeyRows();
            RefreshDirtyState();
            Repaint();
        }

        private void CancelDocumentRefresh()
        {
            if (!_documentRefreshScheduled)
            {
                return;
            }

            _documentRefreshScheduled = false;
            EditorApplication.update -= RefreshDocumentWhenDue;
        }

        private void RebuildKeyRows()
        {
            _keyRows.Clear();
            if (_document != null)
            {
                List<string> keys = _document.GetAllKeys();
                LocalizationEditorLocale fallback =
                    _document.FindLocale(_document.FallbackLocale);
                for (int index = 0; index < keys.Count; index++)
                {
                    string key = keys[index];
                    string fallbackValue =
                        fallback?.FindEntry(key)?.Value ?? string.Empty;
                    string searchText = key;
                    for (int localeIndex = 0;
                         localeIndex < _document.Locales.Count;
                         localeIndex++)
                    {
                        string value = _document.Locales[localeIndex]
                            .FindEntry(key)?.Value;
                        if (!string.IsNullOrEmpty(value))
                        {
                            searchText += "\n" + value;
                        }
                    }

                    _keyRows.Add(
                        new KeyListSnapshot(
                            key,
                            fallbackValue,
                            searchText));
                }
            }

            _keyRowsVersion++;
            _keySearchFilter.Invalidate();
            RebuildLocaleValueRows();
            RefreshTranslationEstimate();
        }

        private void RebuildLocaleValueRows()
        {
            _localeValueRows.Clear();
            if (_document == null || string.IsNullOrEmpty(_selectedKey))
            {
                return;
            }

            LocalizationEditorLocale fallback =
                _document.FindLocale(_document.FallbackLocale);
            string fallbackValue =
                fallback?.FindEntry(_selectedKey)?.Value ?? string.Empty;
            for (int index = 0; index < _document.Locales.Count; index++)
            {
                LocalizationEditorLocale locale = _document.Locales[index];
                LocalizationEditorEntry entry = locale.FindEntry(_selectedKey);
                bool isFallback = string.Equals(
                    locale.Locale,
                    _document.FallbackLocale,
                    StringComparison.OrdinalIgnoreCase);
                string controlName =
                    LocaleValueControlPrefix +
                    index.ToString(CultureInfo.InvariantCulture) + "." +
                    _selectedKey + "." + locale.Locale;
                _localeValueRows.Add(
                    new LocaleValueSnapshot(
                        locale,
                        entry,
                        isFallback,
                        new GUIContent(
                            locale.Locale,
                            BuildLocaleValueTooltip(
                                locale.Locale,
                                entry == null,
                                fallbackValue)),
                        controlName));
            }
        }

        private void RefreshTranslationEstimate()
        {
            if (_document == null || _localeNames.Length == 0)
            {
                _translationEstimateContent.text = "0 strings · 0 chars";
                return;
            }

            GetTranslationEstimate(
                null,
                out int stringCount,
                out int characterCount);
            _translationEstimateContent.text =
                $"{stringCount} strings · {characterCount} chars";
        }

        private static bool MatchesKeySearch(
            KeyListSnapshot row,
            string query)
        {
            return row.SearchText.IndexOf(
                       query,
                       StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private sealed class KeyListSnapshot
        {
            public KeyListSnapshot(
                string key,
                string fallback,
                string searchText)
            {
                Key = key;
                SearchText = searchText ?? string.Empty;
                Primary = new GUIContent(key, fallback);
                Secondary = new GUIContent(
                    string.IsNullOrEmpty(fallback)
                        ? "No fallback text"
                        : fallback,
                    fallback);
            }

            public string Key { get; }
            public string SearchText { get; }
            public GUIContent Primary { get; }
            public GUIContent Secondary { get; }
        }

        private sealed class LocaleValueSnapshot
        {
            public LocaleValueSnapshot(
                LocalizationEditorLocale locale,
                LocalizationEditorEntry entry,
                bool isFallback,
                GUIContent label,
                string controlName)
            {
                Locale = locale;
                Entry = entry;
                IsFallback = isFallback;
                Label = label;
                ControlName = controlName;
            }

            public LocalizationEditorLocale Locale { get; }
            public LocalizationEditorEntry Entry { get; set; }
            public bool IsFallback { get; }
            public GUIContent Label { get; }
            public string ControlName { get; }
        }

        private sealed class FontCoverageRowSnapshot
        {
            public FontCoverageRowSnapshot(
                LocalizationFontCoverageLocaleResult locale,
                bool hasDynamicFonts)
            {
                IsReady = locale.IsReady;
                string missingSummary = IsReady
                    ? "All required glyphs are available."
                    : $"{locale.MissingCodePoints.Count} glyphs are missing.";
                Primary = new GUIContent(locale.Locale, missingSummary);
                Secondary = new GUIContent(
                    $"{locale.CharacterCount} characters",
                    missingSummary);
                Badge = new GUIContent(
                    IsReady ? "Ready" : "Missing",
                    missingSummary);
                MissingCodePoints = new GUIContent(
                    IsReady
                        ? string.Empty
                        : LocalizationFontCoverageUtility.FormatCodePoints(
                            locale.MissingCodePoints,
                            20));
                AffectedKeys = new GUIContent(
                    locale.AffectedKeys.Count == 0
                        ? string.Empty
                        : "Affected keys: " +
                          string.Join(", ", locale.AffectedKeys));
                Guidance = new GUIContent(
                    hasDynamicFonts
                        ? "Dynamic fonts could not source the remaining " +
                          "glyphs. Verify that the source font supports " +
                          "these Unicode values."
                        : "The configured chain is Static. Regenerate a " +
                          "static atlas from the exported character set, " +
                          "or add a Dynamic font.");
            }

            public bool IsReady { get; }
            public GUIContent Primary { get; }
            public GUIContent Secondary { get; }
            public GUIContent Badge { get; }
            public GUIContent MissingCodePoints { get; }
            public GUIContent AffectedKeys { get; }
            public GUIContent Guidance { get; }
        }

        private sealed class CsvChangeRowSnapshot
        {
            public CsvChangeRowSnapshot(LocalizationCsvChange change)
            {
                Change = change;
                string tooltip =
                    $"{change.Locale}:{change.Key}";
                Primary = new GUIContent(change.Key, tooltip);
                Secondary = new GUIContent(
                    change.Locale,
                    tooltip);
                Badge = new GUIContent(
                    change.Kind == LocalizationCsvChangeKind.Update
                        ? "Update"
                        : "New",
                    tooltip);
                Before = new GUIContent(
                    change.Kind == LocalizationCsvChangeKind.Update
                        ? "Before: " + (change.PreviousValue ?? string.Empty)
                        : string.Empty);
                After = new GUIContent(
                    (change.Kind == LocalizationCsvChangeKind.Update
                        ? "After: "
                        : "Value: ") +
                    (change.Value ?? string.Empty));
            }

            public LocalizationCsvChange Change { get; }
            public GUIContent Primary { get; }
            public GUIContent Secondary { get; }
            public GUIContent Badge { get; }
            public GUIContent Before { get; }
            public GUIContent After { get; }
        }

        private sealed class TranslationRowSnapshot
        {
            public TranslationRowSnapshot(
                LocalizationTranslationChange change)
            {
                Primary = new GUIContent(
                    change.TargetLocale,
                    change.TranslatedValue);
                Secondary = new GUIContent(
                    change.TranslatedValue,
                    change.TranslatedValue);
                Value = new GUIContent(change.TranslatedValue);
            }

            public GUIContent Primary { get; }
            public GUIContent Secondary { get; }
            public GUIContent Value { get; }
        }

        private static bool IsEditorBusy()
        {
            return EditorApplication.isPlayingOrWillChangePlaymode ||
                   EditorApplication.isCompiling ||
                   EditorApplication.isUpdating;
        }

        private static string GetEditingLockMessage()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return "Editing is locked while Play Mode is active or " +
                       "changing. Stop Play Mode to edit localization.";
            }

            if (EditorApplication.isCompiling)
            {
                return "Editing is locked while scripts are compiling.";
            }

            return "Editing is temporarily locked while Unity refreshes " +
                   "project assets.";
        }
    }
}
