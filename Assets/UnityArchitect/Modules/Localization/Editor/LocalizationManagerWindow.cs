using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.Localization.Editor
{
    /// <summary>
    /// Editor window for languages, keys, CSV import and export, translation and font coverage.
    /// </summary>
    public sealed partial class LocalizationManagerWindow : EditorWindow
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
            new GUIContent("Remove", "Remove this locale and all of its localized values.");
        private static readonly GUIContent RemoveLocaleCompactContent =
            new GUIContent("Del", "Remove this locale and all of its localized values.");
        private static readonly GUIContent ExcludeCsvChangeContent =
            new GUIContent("Skip", "Exclude this change from the CSV import preview.");
        private static readonly GUIContent PrimaryFontContent =
            new GUIContent("Primary TMP Font", "The font assigned to localized TMP labels.");
        private static readonly GUIContent FallbackFontsContent =
            new GUIContent("Fallback TMP Fonts", "A short, ordered project-owned fallback chain.");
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
            new GUIContent("Block Build When Invalid", "Opt-in build validation. Disabled by default.");
        private static readonly GUIContent UseTmpDefaultActionContent =
            new GUIContent("Use Default", "Use the current TMP default as the primary font.");
        private static readonly GUIContent ApplyFallbacksActionContent =
            new GUIContent("Fallbacks", "Apply the configured TMP fallback chain.");
        private static readonly GUIContent ExportCharacterSetActionContent =
            new GUIContent("Export Set…", "Export the complete localization character set.");
        private static readonly GUIContent CreateDynamicFontActionContent =
            new GUIContent("Create Font…", "Create a Dynamic TMP Font Asset from the source font.");
        private static readonly GUIContent SelectAllCsvActionContent =
            new GUIContent("Select All", "Include every valid CSV preview change.");
        private static readonly GUIContent ApplyCsvActionContent =
            new GUIContent("Apply", "Apply every selected CSV preview change.");
        private static readonly GUIContent DiscardCsvActionContent =
            new GUIContent("Discard", "Discard the CSV import preview.");
        private static readonly GUIContent EnvironmentApiKeyLabelContent =
            new GUIContent("Environment API Key", "Optional environment variable: " + ApiKeyEnvironmentVariable);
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
                new EditorUiList.SearchFilter<KeyListSnapshot>(MatchesKeySearch);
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

        internal static bool TryCreateKey(LocalizationConfig config, string key, string fallbackValue, out string error)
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
                LocalizationConfigEditorUtility.CreateKey(config, key, fallbackValue);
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
                SelectConfig(LocalizationConfigEditorUtility.GetActiveConfig());
            }
        }

        private void OnDisable()
        {
            CancelDocumentRefresh();
            _translationGeneration++;
            _fontProfileObject?.Dispose();
            _fontProfileObject = null;
            _fontProfile = null;
            SessionState.SetString(ApiKeySessionKey, _sessionApiKey ?? string.Empty);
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

            _selectedTab = (ManagerTab)GUILayout.Toolbar((int)_selectedTab, TabLabels, ToolbarOptions);
            EditorGUILayout.Space(5f);

            bool editorBusy = IsEditorBusy();
            if (editorBusy)
            {
                EditorGUILayout.HelpBox(GetEditingLockMessage(), MessageType.Info);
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
                    EditorGUILayout.LabelField("Localization Config", EditorUiStyles.SectionTitle);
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
                EditorGUILayout.LabelField("Localization Config", EditorUiStyles.SectionTitle, ConfigLabelOptions);
                DrawConfigSelector();
                DrawConfigActions();
            }
        }

        private void DrawConfigSelector()
        {
            LocalizationConfig selected =
                (LocalizationConfig)EditorGUILayout.ObjectField(_config, typeof(LocalizationConfig), false);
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
    }
}
