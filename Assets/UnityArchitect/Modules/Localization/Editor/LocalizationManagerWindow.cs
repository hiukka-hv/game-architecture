using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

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
        private ReorderableList _localeList;
        private LocalizationCsvImportPolicy _csvPolicy =
            LocalizationCsvImportPolicy.MergeMissing;
        private ManagerTab _selectedTab;
        private string _customLocale = string.Empty;
        private string _newKey = string.Empty;
        private string _selectedKey = string.Empty;
        private string _renamedKey = string.Empty;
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
                    : LocalizationConfigEditorUtility.GetActiveConfig()
                      ?? LocalizationConfigEditorUtility.FindFirstConfig();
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

            if (_config == null)
            {
                SelectConfig(
                    LocalizationConfigEditorUtility.GetActiveConfig()
                    ?? LocalizationConfigEditorUtility.FindFirstConfig());
            }
        }

        private void OnDisable()
        {
            _translationGeneration++;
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
            EditorGUILayout.Space(6f);
            DrawConfigBar();

            if (_document == null)
            {
                EditorGUILayout.HelpBox(_status, MessageType.Info);
                return;
            }

            string[] tabs =
            {
                "Languages",
                "Text & Keys",
                "Tools",
                "Fonts"
            };
            _selectedTab = (ManagerTab)GUILayout.Toolbar(
                (int)_selectedTab,
                tabs,
                GUILayout.Height(28f));
            EditorGUILayout.Space(5f);

            EditorGUI.BeginChangeCheck();
            using (new EditorGUI.DisabledScope(IsEditorBusy()))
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

            if (EditorGUI.EndChangeCheck())
            {
                RefreshDirtyState();
            }

            DrawFooter();
        }

        private void DrawConfigBar()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField(
                    "Localization Config",
                    EditorStyles.boldLabel,
                    GUILayout.Width(128f));
                LocalizationConfig selected =
                    (LocalizationConfig)EditorGUILayout.ObjectField(
                        _config,
                        typeof(LocalizationConfig),
                        false);
                if (selected != _config)
                {
                    if (CanLeaveCurrentDocument())
                    {
                        SelectConfig(selected);
                    }
                    else
                    {
                        GUIUtility.ExitGUI();
                    }
                }

                using (new EditorGUI.DisabledScope(IsEditorBusy()))
                {
                    if (GUILayout.Button("Create", GUILayout.Width(68f)))
                    {
                        CreateConfig();
                    }

                    using (new EditorGUI.DisabledScope(_config == null))
                    {
                        if (GUILayout.Button("Reload", GUILayout.Width(68f)) &&
                            CanLeaveCurrentDocument())
                        {
                            SelectConfig(_config);
                        }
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
                if (GUILayout.Button(
                        "Add Language...",
                        GUILayout.Height(28f)))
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

                if (GUILayout.Button(
                        _showCustomLocale
                            ? "Hide Custom"
                            : "Custom Locale...",
                        GUILayout.Width(120f),
                        GUILayout.Height(28f)))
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
                            if (GUILayout.Button(
                                    "Add",
                                    GUILayout.Width(56f)))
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
                return;
            }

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
            EditorGUI.LabelField(languageRect, "Language");
            EditorGUI.LabelField(defaultRect, "Default");
            EditorGUI.LabelField(fallbackRect, "Fallback");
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
            EditorGUI.LabelField(
                languageRect,
                GetLocaleDisplayName(locale.Locale));

            bool isDefault = string.Equals(
                locale.Locale,
                _document.DefaultLocale,
                StringComparison.OrdinalIgnoreCase);
            if (EditorGUI.Toggle(defaultRect, isDefault) && !isDefault)
            {
                _document.DefaultLocale = locale.Locale;
            }

            bool isFallback = string.Equals(
                locale.Locale,
                _document.FallbackLocale,
                StringComparison.OrdinalIgnoreCase);
            if (EditorGUI.Toggle(fallbackRect, isFallback) && !isFallback)
            {
                _document.FallbackLocale = locale.Locale;
            }

            if (GUI.Button(removeRect, "Remove"))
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
            const float localeWidth = 72f;
            const float defaultWidth = 48f;
            const float fallbackWidth = 52f;
            const float removeWidth = 64f;
            float languageWidth = Mathf.Max(
                80f,
                rect.width - localeWidth - defaultWidth - fallbackWidth -
                removeWidth - gap * 4f);
            float x = rect.x;

            localeRect = new Rect(x, rect.y, localeWidth, rect.height);
            x += localeWidth + gap;
            languageRect = new Rect(x, rect.y, languageWidth, rect.height);
            x += languageWidth + gap;
            defaultRect = new Rect(x, rect.y, defaultWidth, rect.height);
            x += defaultWidth + gap;
            fallbackRect = new Rect(x, rect.y, fallbackWidth, rect.height);
            x += fallbackWidth + gap;
            removeRect = new Rect(x, rect.y, removeWidth, rect.height);
        }

        private void DrawTranslationsTab()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                DrawKeyList();
                GUILayout.Space(6f);
                DrawSelectedKey();
            }
        }

        private void DrawKeyList()
        {
            using (new EditorGUILayout.VerticalScope(
                       EditorStyles.helpBox,
                       GUILayout.Width(260f),
                       GUILayout.ExpandHeight(true)))
            {
                EditorGUILayout.LabelField("Keys", EditorStyles.boldLabel);
                _filter = EditorGUILayout.TextField(
                    GUIContent.none,
                    _filter,
                    EditorStyles.toolbarSearchField);

                using (new EditorGUILayout.HorizontalScope())
                {
                    _newKey = EditorGUILayout.TextField(_newKey);
                    if (GUILayout.Button("Add", GUILayout.Width(48f)))
                    {
                        AddKey();
                    }
                }

                _keyListScroll = EditorGUILayout.BeginScrollView(
                    _keyListScroll);
                List<string> keys = _document.GetAllKeys();
                LocalizationEditorLocale fallbackLocale =
                    _document.FindLocale(_document.FallbackLocale);
                for (int index = 0; index < keys.Count; index++)
                {
                    string key = keys[index];
                    if (!MatchesFilter(key))
                    {
                        continue;
                    }

                    bool selected = string.Equals(
                        key,
                        _selectedKey,
                        StringComparison.Ordinal);
                    string fallback =
                        fallbackLocale?.FindEntry(key)?.Value ?? string.Empty;
                    if (DrawKeyRow(key, fallback, selected))
                    {
                        SelectKey(key);
                    }
                }
                EditorGUILayout.EndScrollView();
            }
        }

        private static bool DrawKeyRow(
            string key,
            string fallback,
            bool selected)
        {
            const float rowHeight = 42f;
            Rect row = GUILayoutUtility.GetRect(
                0f,
                rowHeight,
                GUILayout.ExpandWidth(true));
            row.width = Mathf.Max(0f, row.width - 2f);

            if (Event.current.type == EventType.Repaint)
            {
                GUI.Box(row, GUIContent.none, EditorStyles.helpBox);
                if (selected)
                {
                    Color selection = EditorGUIUtility.isProSkin
                        ? new Color(0.20f, 0.48f, 0.78f, 0.45f)
                        : new Color(0.18f, 0.45f, 0.82f, 0.28f);
                    EditorGUI.DrawRect(
                        new Rect(
                            row.x + 1f,
                            row.y + 1f,
                            row.width - 2f,
                            row.height - 2f),
                        selection);
                    EditorGUI.DrawRect(
                        new Rect(
                            row.x + 1f,
                            row.y + 1f,
                            3f,
                            row.height - 2f),
                        new Color(0.20f, 0.58f, 0.95f, 1f));
                }

                Rect marker = new Rect(
                    row.x + 8f,
                    row.y + 5f,
                    18f,
                    EditorGUIUtility.singleLineHeight);
                GUI.Label(marker, selected ? "✓" : string.Empty);

                Rect keyRect = new Rect(
                    row.x + 28f,
                    row.y + 3f,
                    row.width - 34f,
                    EditorGUIUtility.singleLineHeight);
                GUI.Label(keyRect, key, EditorStyles.label);

                Rect previewRect = new Rect(
                    keyRect.x,
                    row.y + 20f,
                    keyRect.width,
                    EditorGUIUtility.singleLineHeight);
                GUI.Label(
                    previewRect,
                    new GUIContent(
                        string.IsNullOrEmpty(fallback)
                            ? "No fallback text"
                            : fallback,
                        fallback),
                    EditorStyles.miniLabel);
            }

            EditorGUIUtility.AddCursorRect(row, MouseCursor.Link);
            return GUI.Button(row, GUIContent.none, GUIStyle.none);
        }

        private void DrawSelectedKey()
        {
            using (new EditorGUILayout.VerticalScope(
                       EditorStyles.helpBox,
                       GUILayout.ExpandWidth(true),
                       GUILayout.ExpandHeight(true)))
            {
                if (string.IsNullOrEmpty(_selectedKey) ||
                    !_document.GetAllKeys().Contains(_selectedKey))
                {
                    EditorGUILayout.HelpBox(
                        "Select a key or add a new one.",
                        MessageType.Info);
                    return;
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    _renamedKey = EditorGUILayout.TextField(
                        _renamedKey,
                        EditorStyles.boldLabel);
                    using (new EditorGUI.DisabledScope(
                               string.Equals(
                                   _renamedKey?.Trim(),
                                   _selectedKey,
                                   StringComparison.Ordinal)))
                    {
                        if (GUILayout.Button("Rename", GUILayout.Width(68f)))
                        {
                            RenameSelectedKey();
                        }
                    }

                    if (GUILayout.Button("Remove", GUILayout.Width(68f)))
                    {
                        RemoveSelectedKey();
                        GUIUtility.ExitGUI();
                    }
                }

                _keyDetailScroll = EditorGUILayout.BeginScrollView(
                    _keyDetailScroll);
                for (int index = 0; index < _document.Locales.Count; index++)
                {
                    LocalizationEditorLocale locale = _document.Locales[index];
                    DrawLocaleValue(locale);
                }

                EditorGUILayout.Space(6f);
                DrawKeyTranslation();
                EditorGUILayout.EndScrollView();
            }
        }

        private void DrawLocaleValue(LocalizationEditorLocale locale)
        {
            LocalizationEditorEntry entry = locale.FindEntry(_selectedKey);
            bool isFallback = string.Equals(
                locale.Locale,
                _document.FallbackLocale,
                StringComparison.OrdinalIgnoreCase);
            string fallbackValue = _document
                .FindLocale(_document.FallbackLocale)
                ?.FindEntry(_selectedKey)
                ?.Value ?? string.Empty;

            using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
            {
                GUIContent label = new GUIContent(
                    locale.Locale,
                    BuildLocaleValueTooltip(
                        locale.Locale,
                        entry == null,
                        fallbackValue));
                EditorGUILayout.LabelField(
                    label,
                    EditorStyles.boldLabel,
                    GUILayout.Width(46f));

                string currentValue = entry?.Value ?? string.Empty;
                float fieldHeight = currentValue.IndexOf('\n') >= 0
                    ? 36f
                    : EditorGUIUtility.singleLineHeight + 2f;
                EditorGUI.BeginChangeCheck();
                string nextValue = EditorGUILayout.TextArea(
                    currentValue,
                    GUILayout.Height(fieldHeight));
                if (EditorGUI.EndChangeCheck())
                {
                    if (entry == null)
                    {
                        if (!string.IsNullOrEmpty(nextValue))
                        {
                            locale.Entries.Add(
                                new LocalizationEditorEntry
                                {
                                    Key = _selectedKey,
                                    Value = nextValue
                                });
                        }
                    }
                    else if (!isFallback && string.IsNullOrEmpty(nextValue))
                    {
                        locale.Entries.Remove(entry);
                    }
                    else
                    {
                        entry.Value = nextValue;
                    }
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
                if (GUILayout.Button(
                        _isTranslating
                            ? "Translating..."
                            : "Translate All Languages",
                        GUILayout.Height(30f)))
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
                        EditorStyles.boldLabel);
                    GUILayout.FlexibleSpace();
                    EditorGUILayout.LabelField(
                        GetCredentialStatus(),
                        EditorStyles.miniLabel,
                        GUILayout.Width(138f));
                    if (GUILayout.Button("Setup", GUILayout.Width(52f)))
                    {
                        Application.OpenURL(GoogleCloudTranslationSetupUrl);
                    }
                }

                EditorGUILayout.LabelField(
                    "Only missing or empty values are translated. Results " +
                    "remain a preview until applied.",
                    EditorStyles.wordWrappedMiniLabel);

                string[] localeNames = _document.GetLocaleNames();
                if (localeNames.Length == 0)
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
                    sourceIndex = EditorGUILayout.Popup(
                        "Source Language",
                        sourceIndex,
                        localeNames);
                    _translationSource = localeNames[sourceIndex];

                    GetTranslationEstimate(
                        null,
                        out int stringCount,
                        out int characterCount);
                    EditorGUILayout.LabelField(
                        $"{stringCount} strings · {characterCount} chars",
                        EditorStyles.miniLabel,
                        GUILayout.Width(168f));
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
                                _sessionApiKey = nextKey;
                                SessionState.SetString(
                                    ApiKeySessionKey,
                                    _sessionApiKey);
                            }

                            using (new EditorGUI.DisabledScope(
                                       string.IsNullOrEmpty(
                                           _sessionApiKey)))
                            {
                                if (GUILayout.Button(
                                        "Clear",
                                        GUILayout.Width(52f)))
                                {
                                    _sessionApiKey = string.Empty;
                                    SessionState.EraseString(
                                        ApiKeySessionKey);
                                }
                            }
                        }

                        EditorGUILayout.LabelField(
                            new GUIContent(
                                "Environment API Key",
                                "Optional environment variable: " +
                                ApiKeyEnvironmentVariable),
                            new GUIContent(
                                string.IsNullOrEmpty(_environmentApiKey)
                                    ? "Not detected"
                                    : "Detected",
                                "The environment key is read-only here and " +
                                "is never stored in the project."),
                            EditorStyles.miniLabel);
                    }
                }
            }

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField("CSV", EditorStyles.boldLabel);
                _csvPolicy =
                    (LocalizationCsvImportPolicy)EditorGUILayout.EnumPopup(
                        "Import Policy",
                        _csvPolicy);

                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Export CSV"))
                    {
                        ExportCsv();
                    }
                    if (GUILayout.Button("Preview CSV Import"))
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

            using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
            {
                LocalizationFontCoverageProfile selected =
                    (LocalizationFontCoverageProfile)EditorGUILayout.ObjectField(
                        "Coverage Profile",
                        _fontProfile,
                        typeof(LocalizationFontCoverageProfile),
                        false);
                if (selected != _fontProfile)
                {
                    _fontProfile = selected;
                    _fontReport = null;
                    _fontPopulationStatus = string.Empty;
                }

                if (GUILayout.Button("Create", GUILayout.Width(68f)))
                {
                    CreateFontProfile();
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
                new SerializedObject(_fontProfile);
            profileObject.Update();
            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(
                profileObject.FindProperty("primaryFont"),
                new GUIContent(
                    "Primary TMP Font",
                    "The font assigned to localized TMP labels."));
            EditorGUILayout.PropertyField(
                profileObject.FindProperty("fallbackFonts"),
                new GUIContent(
                    "Fallback TMP Fonts",
                    "A short, ordered project-owned fallback chain."),
                true);
            EditorGUILayout.PropertyField(
                profileObject.FindProperty("dynamicSourceFont"),
                new GUIContent(
                    "Dynamic Source Font",
                    "Optional .ttf/.otf source used to create a Dynamic TMP " +
                    "Font Asset for development testing."));
            EditorGUILayout.PropertyField(
                profileObject.FindProperty("extraRuntimeCharacters"),
                new GUIContent(
                    "Extra Runtime Characters",
                    "Characters created at runtime and therefore absent from " +
                    "the localization tables, such as player-name alphabets."));
            EditorGUILayout.PropertyField(
                profileObject.FindProperty("validateOnBuild"),
                new GUIContent(
                    "Block Build When Invalid",
                    "Opt-in build validation. Disabled by default."));
            if (EditorGUI.EndChangeCheck() &&
                profileObject.ApplyModifiedProperties())
            {
                _fontReport = null;
                _fontPopulationStatus = string.Empty;
            }

            DrawFontChainSummary();

            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(
                           TMP_Settings.instance == null ||
                           TMP_Settings.defaultFontAsset == null))
                {
                    if (GUILayout.Button("Use TMP Default"))
                    {
                        profileObject.Update();
                        profileObject.FindProperty("primaryFont")
                            .objectReferenceValue =
                            TMP_Settings.defaultFontAsset;
                        profileObject.ApplyModifiedProperties();
                        _fontReport = null;
                    }
                }

                using (new EditorGUI.DisabledScope(
                           _fontProfile.PrimaryFont == null))
                {
                    if (GUILayout.Button("Apply Fallbacks"))
                    {
                        ExecuteFontAction(
                            () =>
                            {
                                LocalizationFontCoverageUtility
                                    .ApplyFallbacks(_fontProfile);
                                _fontReport =
                                    LocalizationFontCoverageUtility.Analyze(
                                        _fontProfile);
                                _status = "TMP fallback chain applied.";
                            });
                    }

                    if (GUILayout.Button("Check All Languages"))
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
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(
                           _fontProfile.LocalizationConfig == null))
                {
                    if (GUILayout.Button("Export Character Set..."))
                    {
                        ExportFontCharacterSet();
                    }
                }

                using (new EditorGUI.DisabledScope(
                           _fontProfile.DynamicSourceFont == null))
                {
                    if (GUILayout.Button("Create Dynamic TMP Font..."))
                    {
                        CreateDynamicFontAsset();
                    }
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
                    SerializedObject profileObject =
                        new SerializedObject(profile);
                    profileObject.FindProperty("localizationConfig")
                        .objectReferenceValue = _config;
                    if (TMP_Settings.instance != null)
                    {
                        profileObject.FindProperty("primaryFont")
                            .objectReferenceValue =
                            TMP_Settings.defaultFontAsset;
                    }
                    profileObject.ApplyModifiedPropertiesWithoutUndo();
                    AssetDatabase.SaveAssets();
                    _fontProfile = profile;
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
                    SerializedObject profileObject =
                        new SerializedObject(_fontProfile);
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

            for (int index = 0; index < _fontReport.Locales.Count; index++)
            {
                LocalizationFontCoverageLocaleResult locale =
                    _fontReport.Locales[index];
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    EditorGUILayout.LabelField(
                        locale.IsReady
                            ? $"{locale.Locale} · Ready · " +
                              $"{locale.CharacterCount} characters"
                            : $"{locale.Locale} · " +
                              $"{locale.MissingCodePoints.Count} missing · " +
                              $"{locale.CharacterCount} characters",
                        EditorStyles.boldLabel);
                    if (!locale.IsReady)
                    {
                        EditorGUILayout.SelectableLabel(
                            LocalizationFontCoverageUtility.FormatCodePoints(
                                locale.MissingCodePoints,
                                20),
                            EditorStyles.wordWrappedMiniLabel,
                            GUILayout.MinHeight(
                                EditorGUIUtility.singleLineHeight * 2f));
                        if (locale.AffectedKeys.Count > 0)
                        {
                            EditorGUILayout.LabelField(
                                "Affected keys: " +
                                string.Join(", ", locale.AffectedKeys),
                                EditorStyles.wordWrappedMiniLabel);
                        }
                        EditorGUILayout.LabelField(
                            LocalizationFontCoverageUtility.HasDynamicFonts(
                                _fontProfile)
                                ? "Dynamic fonts could not source the " +
                                  "remaining glyphs. Verify the source font " +
                                  "supports these Unicode values."
                                : "The configured chain is Static. Regenerate " +
                                  "a static atlas from the exported character " +
                                  "set, or add a Dynamic font.",
                            EditorStyles.wordWrappedMiniLabel);
                    }
                }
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
                if (GUILayout.Button("Discard Preview"))
                {
                    _csvPreview = null;
                }
                return;
            }

            bool validSelection = _csvPreview.TryBuildSelectedDocument(
                _document,
                out LocalizationEditorDocument selectedDocument,
                out List<string> selectionIssues);
            int addedValues = _csvPreview.GetCount(
                LocalizationCsvChangeKind.Add);
            int updatedValues = _csvPreview.GetCount(
                LocalizationCsvChangeKind.Update);
            EditorGUILayout.HelpBox(
                $"Selected: {_csvPreview.GetAddedLocaleCount()} locales, " +
                $"{_csvPreview.GetAddedKeyCount()} keys, " +
                $"{addedValues} values added, " +
                $"{updatedValues} values updated. " +
                $"Excluded: {_csvPreview.ExcludedCount}.",
                validSelection
                    ? MessageType.Info
                    : MessageType.Error);
            DrawIssues(selectionIssues);

            DrawCsvChanges(
                "Updates",
                LocalizationCsvChangeKind.Update);
            DrawCsvChanges(
                "New",
                LocalizationCsvChangeKind.Add);

            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(
                           _csvPreview.ExcludedCount == 0))
                {
                    if (GUILayout.Button("Select All"))
                    {
                        _csvPreview.ResetExclusions();
                    }
                }

                using (new EditorGUI.DisabledScope(
                           !validSelection ||
                           _csvPreview.IncludedCount == 0))
                {
                    if (GUILayout.Button("Apply All Selected"))
                    {
                        _document = selectedDocument;
                        _csvPreview = null;
                        ReconcileEditorState();
                        _status =
                            "All selected CSV changes applied in memory.";
                    }
                }
                if (GUILayout.Button("Discard Preview"))
                {
                    _csvPreview = null;
                }
            }
        }

        private void DrawCsvChanges(
            string title,
            LocalizationCsvChangeKind kind)
        {
            int count = _csvPreview.GetCount(kind);
            if (count == 0)
            {
                return;
            }

            EditorGUILayout.Space(5f);
            EditorGUILayout.LabelField(
                $"{title} ({count})",
                EditorStyles.boldLabel);

            for (int index = 0;
                 index < _csvPreview.Changes.Count;
                 index++)
            {
                LocalizationCsvChange change =
                    _csvPreview.Changes[index];
                if (!change.Included || change.Kind != kind)
                {
                    continue;
                }

                using (new EditorGUILayout.HorizontalScope(
                           EditorStyles.helpBox))
                {
                    using (new EditorGUILayout.VerticalScope())
                    {
                        EditorGUILayout.LabelField(
                            $"{change.Key} · {change.Locale}",
                            EditorStyles.boldLabel);
                        if (kind == LocalizationCsvChangeKind.Update)
                        {
                            EditorGUILayout.LabelField(
                                $"Before: {change.PreviousValue}",
                                EditorStyles.wordWrappedMiniLabel);
                            EditorGUILayout.LabelField(
                                $"After: {change.Value}",
                                EditorStyles.wordWrappedMiniLabel);
                        }
                        else
                        {
                            EditorGUILayout.LabelField(
                                change.Value,
                                EditorStyles.wordWrappedMiniLabel);
                        }
                    }

                    if (GUILayout.Button(
                            "×",
                            GUILayout.Width(26f),
                            GUILayout.Height(24f)))
                    {
                        change.Included = false;
                        _status =
                            $"Excluded CSV change '{change.Locale}:{change.Key}'.";
                    }
                }
            }
        }

        private void DrawTranslationPreview()
        {
            EditorGUILayout.HelpBox(
                $"Translation preview: " +
                $"{_translationPreview.Changes.Count} changes from " +
                $"{_translationPreview.SourceCharacters} source characters.",
                _translationPreview.Issues.Count == 0
                    ? MessageType.Info
                    : MessageType.Warning);
            DrawIssues(_translationPreview.Issues);

            for (int index = 0;
                 index < _translationPreview.Changes.Count;
                 index++)
            {
                LocalizationTranslationChange change =
                    _translationPreview.Changes[index];
                EditorGUILayout.LabelField(
                    change.TargetLocale,
                    change.TranslatedValue);
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(
                           _translationPreview.Changes.Count == 0))
                {
                    if (GUILayout.Button("Apply Preview"))
                    {
                        ApplyTranslationPreview();
                    }
                }
                if (GUILayout.Button("Discard Preview"))
                {
                    ClearTranslationPreview();
                }
            }
        }

        private void DrawFooter()
        {
            EditorGUILayout.Space(4f);
            using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField(
                    hasUnsavedChanges ? "* " + _status : _status,
                    EditorStyles.miniLabel);
                GUILayout.FlexibleSpace();
                using (new EditorGUI.DisabledScope(
                           _document == null || IsEditorBusy()))
                {
                    if (GUILayout.Button("Validate", GUILayout.Width(78f)))
                    {
                        Execute(
                            () =>
                            {
                                LocalizationConfigEditorUtility
                                    .ValidateDocument(_document);
                                _status = "Localization document is valid.";
                            });
                    }

                    using (new EditorGUI.DisabledScope(!hasUnsavedChanges))
                    {
                        if (GUILayout.Button(
                                "Save Changes",
                                GUILayout.Width(108f)))
                        {
                            TrySaveDocument();
                        }
                    }
                }
            }
        }

        private void SelectConfig(LocalizationConfig config)
        {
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
            ClearTranslationPreview();
            _fontProfile = LocalizationFontCoverageUtility.FindProfile(config);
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
                    LocalizationConfigEditorUtility.CreateConfig(path)));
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
            Execute(
                () =>
                {
                    if (_document.Locales.Count <= 1)
                    {
                        throw new InvalidOperationException(
                            "At least one locale is required.");
                    }
                    if (string.Equals(
                            locale.Locale,
                            _document.FallbackLocale,
                            StringComparison.OrdinalIgnoreCase))
                    {
                        throw new InvalidOperationException(
                            "Choose another fallback locale before removing " +
                            "the current fallback.");
                    }
                    if (!EditorUtility.DisplayDialog(
                            "Remove Locale",
                            $"Remove '{locale.Locale}' and all of its values?",
                            "Remove",
                            "Cancel"))
                    {
                        return;
                    }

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
                    if (_document.GetAllKeys().Contains(key))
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
            _selectedKey = key ?? string.Empty;
            _renamedKey = _selectedKey;
            _keyDetailScroll = Vector2.zero;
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
                _renamedKey = _selectedKey;
                return;
            }

            if (!string.Equals(
                    requested,
                    _selectedKey,
                    StringComparison.Ordinal) &&
                !EditorUtility.DisplayDialog(
                    "Rename Localization Key",
                    "Serialized Inspector fields store the selected key " +
                    "value and are not rewritten automatically. Rename " +
                    $"'{_selectedKey}' to '{requested}' anyway? Invalid " +
                    "references will be highlighted in their Inspectors.",
                    "Rename",
                    "Cancel"))
            {
                _renamedKey = _selectedKey;
                return;
            }

            Execute(
                () =>
                {
                    string next = _renamedKey?.Trim();
                    if (string.IsNullOrEmpty(next))
                    {
                        throw new InvalidOperationException(
                            "Localization key cannot be empty.");
                    }
                    if (_document.GetAllKeys().Contains(next) &&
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
                });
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
                    _status = "CSV import preview is ready.";
                });
        }

        private async void TranslateSelectedKeyAsync()
        {
            int generation = ++_translationGeneration;
            LocalizationConfig requestConfig = _config;
            string requestKey = _selectedKey;
            _isTranslating = true;
            ClearTranslationPreview();
            _status = $"Translating '{requestKey}'...";
            Repaint();

            try
            {
                List<string> targets = new List<string>();
                for (int index = 0; index < _document.Locales.Count; index++)
                {
                    string locale = _document.Locales[index].Locale;
                    if (!string.Equals(
                            locale,
                            _translationSource,
                            StringComparison.OrdinalIgnoreCase))
                    {
                        targets.Add(locale);
                    }
                }

                LocalizationTranslationPreview preview =
                    await GoogleCloudTranslationClient.TranslateAsync(
                        _document.Clone(),
                        _translationSource,
                        targets,
                        EffectiveApiKey,
                        true,
                        requestKey);
                if (this == null ||
                    generation != _translationGeneration ||
                    requestConfig != _config ||
                    !string.Equals(
                        requestKey,
                        _selectedKey,
                        StringComparison.Ordinal))
                {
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
        }

        private void ClearTranslationPreview()
        {
            _translationPreview = null;
            _translationPreviewKey = string.Empty;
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
            string[] locales = _document.GetLocaleNames();
            if (locales.Length == 0)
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
                _renamedKey = _selectedKey;
            }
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

        private bool MatchesFilter(string key)
        {
            if (string.IsNullOrWhiteSpace(_filter))
            {
                return true;
            }
            if (key.IndexOf(
                    _filter,
                    StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }
            for (int index = 0; index < _document.Locales.Count; index++)
            {
                LocalizationEditorEntry entry =
                    _document.Locales[index].FindEntry(key);
                if ((entry?.Value?.IndexOf(
                         _filter,
                         StringComparison.OrdinalIgnoreCase) ?? -1) >= 0)
                {
                    return true;
                }
            }
            return false;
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

        private void Execute(Action action)
        {
            try
            {
                action();
                RefreshDirtyState();
                Repaint();
            }
            catch (Exception exception)
            {
                _status = exception.Message;
                Debug.LogException(exception);
            }
        }

        private static bool IsEditorBusy()
        {
            return EditorApplication.isPlayingOrWillChangePlaymode ||
                   EditorApplication.isCompiling ||
                   EditorApplication.isUpdating;
        }
    }
}
