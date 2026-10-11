using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;
using UnityArchitect.Platforms.Unity.Save;
using UnityArchitect.Systems.Save;

namespace UnityArchitect.Platforms.Unity.Save.Editor
{
    public sealed class SaveManagerWindow : EditorWindow
    {
        private const float WideLayoutThreshold = 620f;
        private static readonly UTF8Encoding StrictUtf8 =
            new UTF8Encoding(false, true);
        private static readonly GUILayoutOption[] SearchFieldOptions =
        {
            GUILayout.Height(EditorUiMetrics.ToolbarHeight)
        };
        private static readonly GUILayoutOption[] FixedEntryListOptions =
        {
            GUILayout.Width(270f),
            GUILayout.ExpandHeight(true)
        };
        private static readonly GUILayoutOption[] FlexibleEntryListOptions =
        {
            GUILayout.MinHeight(180f),
            GUILayout.ExpandWidth(true)
        };
        private static readonly GUILayoutOption[] ControlHeightOptions =
        {
            GUILayout.Height(EditorUiMetrics.ControlHeight)
        };
        private static readonly GUILayoutOption[] PayloadOptions =
        {
            GUILayout.ExpandHeight(true)
        };
        private static readonly GUILayoutOption[] MetricLabelOptions =
        {
            GUILayout.Width(110f)
        };
        private static readonly GUILayoutOption[] MetricValueOptions =
        {
            GUILayout.Height(18f)
        };

        private readonly List<SaveFileEntry> _entries =
            new List<SaveFileEntry>();
        private readonly EditorUiList.SearchFilter<SaveFileEntry>
            _entryFilter =
                new EditorUiList.SearchFilter<SaveFileEntry>(
                    MatchesEntrySearch);
        private readonly GUIContent _slotCountContent =
            new GUIContent("Slots (0)");
        private int _entryVersion;
        private int _saveFileCount;

        [SerializeField]
        private SaveConfig _config;
        private Vector2 _listScroll;
        private Vector2 _previewScroll;
        private string _search = string.Empty;
        private string _selectedPath;
        private string _resolvedDirectory = string.Empty;
        private string _status = "Ready";

        [MenuItem("Tools/Unity Architect/Save/Save Manager")]
        public static void Open()
        {
            SaveManagerWindow window =
                GetWindow<SaveManagerWindow>();
            window.titleContent = new GUIContent("Save Manager");
            window.minSize = EditorUiMetrics.DefaultManagerMinSize;
            window.Show();
        }

        public static void Open(SaveConfig config)
        {
            SaveManagerWindow window =
                GetWindow<SaveManagerWindow>();
            window.titleContent = new GUIContent("Save Manager");
            window.minSize = EditorUiMetrics.DefaultManagerMinSize;
            SaveEditorDataUtility.SetActiveConfig(config);
            window._config = config;
            window._selectedPath = null;
            window.RefreshEntries();
            window.Show();
        }

        private void OnEnable()
        {
            titleContent = new GUIContent("Save Manager");
            minSize = EditorUiMetrics.DefaultManagerMinSize;
            SaveEditorDataUtility.ActiveSelectionChanged += RefreshActiveConfig;
            EditorApplication.projectChanged += RefreshActiveConfig;
            RefreshActiveConfig();
        }

        private void OnDisable()
        {
            SaveEditorDataUtility.ActiveSelectionChanged -= RefreshActiveConfig;
            EditorApplication.projectChanged -= RefreshActiveConfig;
        }

        private void RefreshActiveConfig()
        {
            _config = SaveEditorDataUtility.FindDefaultConfig();
            _selectedPath = null;
            RefreshEntries();
            Repaint();
        }

        private void OnGUI()
        {
            EditorUiLayout.DrawPageHeader(
                "Local Save Manager",
                "Inspect and manage Editor saves under persistentDataPath.");

            SaveConfig nextConfig =
                (SaveConfig)EditorGUILayout.ObjectField(
                    "Save Config",
                    _config,
                    typeof(SaveConfig),
                    false);
            if (nextConfig != _config)
            {
                SaveEditorDataUtility.SetActiveConfig(nextConfig);
                _config = nextConfig;
                _selectedPath = null;
                RefreshEntries();
            }

            if (_config == null)
            {
                EditorGUILayout.HelpBox(
                    "Choose a SaveConfig explicitly when multiple configs exist, or create one.",
                    MessageType.Warning);

                bool editorBusy =
                    EditorApplication.isPlayingOrWillChangePlaymode ||
                    EditorApplication.isCompiling ||
                    EditorApplication.isUpdating;

                using (new EditorGUI.DisabledScope(editorBusy))
                {
                    if (EditorUiLayout.PrimaryButton(
                            "Create Save Config..."))
                    {
                        try
                        {
                            CreateSaveConfig();
                        }
                        catch (Exception exception)
                        {
                            Debug.LogException(exception);
                            EditorUtility.DisplayDialog(
                                "Create Save Config",
                                exception.Message,
                                "OK");
                        }
                    }
                }

                return;
            }

            DrawDirectoryToolbar();

            if (EditorGUIUtility.currentViewWidth < WideLayoutThreshold)
            {
                DrawEntryList(false);
                EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
                DrawSelectedEntry();
            }
            else
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    DrawEntryList(true);
                    DrawSelectedEntry();
                }
            }

            EditorUiLayout.DrawStatus(_status);
        }

        private void DrawDirectoryToolbar()
        {
            EditorUiLayout.DrawReadOnlyField(
                "Save Folder",
                _resolvedDirectory);

            if (EditorGUIUtility.currentViewWidth < 420f)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    DrawRefreshAction();
                    DrawRevealAction();
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    DrawImportAction();
                    DrawDeleteAllAction();
                }
                return;
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                DrawRefreshAction();
                DrawRevealAction();
                DrawImportAction();
                DrawDeleteAllAction();
            }
        }

        private void DrawRefreshAction()
        {
            if (EditorUiLayout.CompactButton(
                    "Refresh",
                    EditorUiMetrics.StandardActionWidth,
                    "Refresh Editor save slots."))
            {
                RefreshEntries();
            }
        }

        private void DrawRevealAction()
        {
            if (EditorUiLayout.CompactButton(
                    "Reveal",
                    EditorUiMetrics.StandardActionWidth,
                    "Reveal the Editor save folder."))
            {
                SaveEditorDataUtility.RevealSaveDirectory(_config);
            }
        }

        private void DrawImportAction()
        {
            using (new EditorGUI.DisabledScope(
                       SaveEditorDataUtility.IsEditorBusy()))
            {
                if (EditorUiLayout.CompactButton(
                        "Import",
                        EditorUiMetrics.StandardActionWidth,
                        "Import a save file into this folder."))
                {
                    ImportSave();
                }
            }
        }

        private void DrawDeleteAllAction()
        {
            using (new EditorGUI.DisabledScope(
                       SaveEditorDataUtility.IsEditorBusy() ||
                       _saveFileCount == 0))
            {
                if (EditorUiLayout.CompactButton(
                        "Delete All",
                        EditorUiMetrics.StandardActionWidth,
                        "Delete every Editor save after confirmation."))
                {
                    DeleteAll();
                }
            }
        }

        private void CreateSaveConfig()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode ||
                EditorApplication.isCompiling ||
                EditorApplication.isUpdating)
            {
                throw new InvalidOperationException(
                    "Wait for the Editor to be idle and exit Play Mode " +
                    "before creating a SaveConfig asset.");
            }

            SaveConfig existing =
                SaveEditorDataUtility.FindDefaultConfig();
            if (existing != null)
            {
                _config = existing;
                _selectedPath = null;
                RefreshEntries();
                Selection.activeObject = existing;
                EditorGUIUtility.PingObject(existing);
                return;
            }

            string assetPath =
                EditorUtility.SaveFilePanelInProject(
                    "Create Save Config",
                    "SaveConfig",
                    "asset",
                    "Choose the project folder and name for the SaveConfig asset.",
                    "Assets");

            if (string.IsNullOrEmpty(assetPath))
            {
                return;
            }

            if (!assetPath.StartsWith(
                    "Assets/",
                    StringComparison.Ordinal) ||
                !string.IsNullOrEmpty(
                    AssetDatabase.AssetPathToGUID(assetPath)))
            {
                throw new InvalidOperationException(
                    $"Cannot create SaveConfig at '{assetPath}'. Choose " +
                    "an unused path inside the project's Assets folder.");
            }

            SaveConfig config =
                ScriptableObject.CreateInstance<SaveConfig>();

            try
            {
                AssetDatabase.CreateAsset(config, assetPath);
            }
            catch
            {
                UnityEngine.Object.DestroyImmediate(config);
                throw;
            }

            Undo.RegisterCreatedObjectUndo(
                config,
                "Create Save Config");
            AssetDatabase.SaveAssets();

            SaveEditorDataUtility.SetActiveConfig(config);
            _config = config;
            _selectedPath = null;
            RefreshEntries();
            _status = $"Created SaveConfig at '{assetPath}'.";
            Selection.activeObject = config;
            EditorGUIUtility.PingObject(config);
        }

        private void DrawSearch()
        {
            _search = EditorGUILayout.TextField(
                GUIContent.none,
                _search ?? string.Empty,
                EditorStyles.toolbarSearchField,
                SearchFieldOptions);
        }

        private void DrawEntryList(bool fixedWidth)
        {
            using (new EditorGUILayout.VerticalScope(
                       EditorStyles.helpBox,
                       fixedWidth
                           ? FixedEntryListOptions
                           : FlexibleEntryListOptions))
            {
                EditorGUILayout.LabelField(
                    _slotCountContent,
                    EditorStyles.boldLabel);
                DrawSearch();
                _listScroll = EditorGUILayout.BeginScrollView(_listScroll);

                IReadOnlyList<int> visibleIndices =
                    _entryFilter.GetVisibleIndices(
                        _entries,
                        _search,
                        _entryVersion);
                for (int visibleIndex = 0;
                     visibleIndex < visibleIndices.Count;
                     visibleIndex++)
                {
                    SaveFileEntry entry =
                        _entries[visibleIndices[visibleIndex]];

                    bool selected = string.Equals(
                        _selectedPath,
                        entry.Path,
                        StringComparison.OrdinalIgnoreCase);
                    if (EditorUiList.SelectableRow(
                            entry.PrimaryContent,
                            entry.SecondaryContent,
                            entry.BadgeContent,
                            selected))
                    {
                        _selectedPath = entry.Path;
                        _previewScroll = Vector2.zero;
                    }
                }

                if (visibleIndices.Count == 0)
                {
                    EditorGUILayout.HelpBox(
                        _entries.Count == 0
                            ? "No save slots found."
                            : "No save slot matches this search.",
                        MessageType.None);
                }

                EditorGUILayout.EndScrollView();
            }
        }

        private void DrawSelectedEntry()
        {
            using (new EditorGUILayout.VerticalScope())
            {
                SaveFileEntry entry = GetSelectedEntry();
                if (entry == null)
                {
                    EditorGUILayout.HelpBox(
                        "Select a save slot to inspect its metadata and JSON payload.",
                        MessageType.None);
                    return;
                }

                EditorGUILayout.LabelField(entry.Key, EditorStyles.boldLabel);
                DrawMetric("Format", entry.Format);
                DrawMetric("Schema", entry.Schema);
                DrawMetric("Size", entry.SizeText);
                DrawMetric("Modified UTC", entry.ModifiedText);
                DrawMetric("Integrity", entry.Integrity);

                if (EditorGUIUtility.currentViewWidth < 420f)
                {
                    DrawEntryActionsStacked(entry);
                }
                else
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        DrawExportAction(entry);
                        DrawCopyAction(entry);
                        DrawDeleteAction(entry);
                    }
                }

                EditorGUILayout.LabelField("Payload Preview", EditorStyles.boldLabel);
                _previewScroll = EditorGUILayout.BeginScrollView(_previewScroll);
                EditorGUILayout.SelectableLabel(
                    entry.Preview ?? string.Empty,
                    EditorStyles.textArea,
                    PayloadOptions);
                EditorGUILayout.EndScrollView();
            }
        }

        private void DrawEntryActionsStacked(SaveFileEntry entry)
        {
            if (GUILayout.Button("Export", ControlHeightOptions))
            {
                Export(entry);
            }

            using (new EditorGUI.DisabledScope(!entry.IsValid))
            {
                if (GUILayout.Button("Copy JSON", ControlHeightOptions))
                {
                    CopyJson(entry);
                }
            }

            using (new EditorGUI.DisabledScope(
                       SaveEditorDataUtility.IsEditorBusy()))
            {
                if (GUILayout.Button("Delete", ControlHeightOptions))
                {
                    Delete(entry);
                }
            }
        }

        private void DrawExportAction(SaveFileEntry entry)
        {
            if (!EditorUiLayout.CompactButton(
                    "Export",
                    EditorUiMetrics.StandardActionWidth,
                    "Export this save slot."))
            {
                return;
            }

            Export(entry);
        }

        private void DrawCopyAction(SaveFileEntry entry)
        {
            using (new EditorGUI.DisabledScope(!entry.IsValid))
            {
                if (EditorUiLayout.CompactButton(
                        "Copy JSON",
                        EditorUiMetrics.StandardActionWidth))
                {
                    CopyJson(entry);
                }
            }
        }

        private void DrawDeleteAction(SaveFileEntry entry)
        {
            using (new EditorGUI.DisabledScope(
                       SaveEditorDataUtility.IsEditorBusy()))
            {
                if (EditorUiLayout.CompactButton(
                        "Delete",
                        EditorUiMetrics.StandardActionWidth))
                {
                    Delete(entry);
                }
            }
        }

        private void CopyJson(SaveFileEntry entry)
        {
            EditorGUIUtility.systemCopyBuffer = entry.Preview;
            _status = $"Copied JSON for '{entry.Key}'.";
        }

        private void RefreshEntries()
        {
            _entries.Clear();
            _saveFileCount = 0;
            _slotCountContent.text = "Slots (0)";
            _resolvedDirectory = string.Empty;
            _entryVersion++;
            _entryFilter.Invalidate();

            if (_config == null)
            {
                _status = "No SaveConfig selected.";
                return;
            }

            try
            {
                _config.Validate();
                string directory = _config.ResolveDirectoryPath();
                _resolvedDirectory = directory;
                if (!Directory.Exists(directory))
                {
                    _status = "Save directory does not exist yet.";
                    return;
                }

                _saveFileCount = SaveEditorDataUtility.FindSaveFiles(_config).Length;
                string[] paths = Directory.GetFiles(
                    directory,
                    "*" + SaveConfig.FileExtension,
                    SearchOption.TopDirectoryOnly);
                Array.Sort(paths, StringComparer.OrdinalIgnoreCase);

                for (int index = 0; index < paths.Length; index++)
                {
                    _entries.Add(InspectFile(paths[index]));
                }
                _slotCountContent.text = $"Slots ({_entries.Count})";

                if (GetSelectedEntry() == null)
                {
                    _selectedPath = _entries.Count == 0
                        ? null
                        : _entries[0].Path;
                }

                _status = $"Loaded {_entries.Count} save slot(s), {_saveFileCount} file(s) including recovery artifacts.";
            }
            catch (Exception exception)
            {
                _status = exception.Message;
            }

            Repaint();
        }

        private static SaveFileEntry InspectFile(string path)
        {
            FileInfo info = new FileInfo(path);
            SaveFileEntry result = new SaveFileEntry
            {
                Key = Path.GetFileNameWithoutExtension(path),
                Path = path,
                Size = info.Length,
                ModifiedUtc = info.LastWriteTimeUtc,
                Format = "Unknown",
                Schema = "—"
            };

            try
            {
                byte[] data = File.ReadAllBytes(path);
                string json = StrictUtf8.GetString(data);
                if (string.IsNullOrWhiteSpace(json))
                {
                    throw new InvalidDataException("File is empty.");
                }

                SaveEnvelopeProbe envelope =
                    JsonUtility.FromJson<SaveEnvelopeProbe>(json);

                bool isLegacyPayload =
                    envelope == null ||
                    (envelope.FormatVersion == 0 &&
                     string.IsNullOrEmpty(envelope.Payload));

                if (isLegacyPayload)
                {
                    result.Preview = json;
                    result.Format = "Legacy / unversioned";
                    result.Schema = "0";
                    result.Integrity = "Readable (no checksum)";
                }
                else
                {
                    ValidateEnvelope(envelope);

                    byte[] payload = Convert.FromBase64String(envelope.Payload);
                    if (payload.Length == 0)
                    {
                        throw new InvalidDataException(
                            "Save envelope payload is empty.");
                    }

                    if (envelope.FormatVersion == SaveEnvelopeFormat.Current)
                    {
                        ValidateChecksum(
                            payload,
                            envelope.PayloadChecksum);
                    }

                    result.Preview = StrictUtf8.GetString(payload);
                    result.Format = $"Envelope v{envelope.FormatVersion}";
                    result.Schema = envelope.SchemaVersion.ToString();
                    result.Integrity =
                        envelope.FormatVersion == SaveEnvelopeFormat.Current
                            ? "SHA-256 verified"
                            : "Readable (no checksum)";
                }

                result.IsValid = true;
            }
            catch (Exception exception)
            {
                result.IsValid = false;
                result.Error = exception.Message;
                result.Integrity = "Failed: " + exception.Message;
                result.Preview = "Unable to decode save file:\n" + exception;
            }

            result.RefreshDisplay();

            return result;
        }

        private static void ValidateEnvelope(
            SaveEnvelopeProbe envelope)
        {
            if (!SaveEnvelopeFormat.IsSupported(envelope.FormatVersion))
            {
                throw new InvalidDataException(
                    $"Save envelope format {envelope.FormatVersion} is " +
                    "unsupported.");
            }

            if (envelope.SchemaVersion < 0)
            {
                throw new InvalidDataException(
                    "Save envelope schema version cannot be negative.");
            }

            if (string.IsNullOrWhiteSpace(envelope.Payload))
            {
                throw new InvalidDataException(
                    "Save envelope payload is missing.");
            }
        }

        private static void ValidateChecksum(
            byte[] payload,
            string expectedChecksum)
        {
            if (string.IsNullOrWhiteSpace(expectedChecksum))
            {
                throw new InvalidDataException(
                    "Save envelope checksum is missing.");
            }

            string actualChecksum;

            using (SHA256 sha256 = SHA256.Create())
            {
                actualChecksum = Convert.ToBase64String(
                    sha256.ComputeHash(payload));
            }

            if (!string.Equals(
                    actualChecksum,
                    expectedChecksum,
                    StringComparison.Ordinal))
            {
                throw new InvalidDataException(
                    "Save payload checksum does not match.");
            }
        }

        private void ImportSave()
        {
            string source = EditorUtility.OpenFilePanel(
                "Import Save",
                string.Empty,
                "save");
            if (string.IsNullOrEmpty(source))
            {
                return;
            }

            SaveFileEntry inspected = InspectFile(source);
            if (!inspected.IsValid)
            {
                EditorUtility.DisplayDialog(
                    "Import Save",
                    "The selected file is not a readable save:\n" +
                    inspected.Error,
                    "OK");
                return;
            }

            string key = Path.GetFileNameWithoutExtension(source);
            try
            {
                SaveKeyValidator.Validate(key);
            }
            catch (ArgumentException exception)
            {
                EditorUtility.DisplayDialog(
                    "Import Save",
                    "The file name must be a valid save key:\n" +
                    exception.Message,
                    "OK");
                return;
            }

            SaveConfig config = _config;
            string destination = GetImportDestination(config, key);
            if (HasExistingSave(destination) &&
                !EditorUtility.DisplayDialog(
                    "Replace Save",
                    $"Replace existing save or recovery data for '{key}'?",
                    "Replace",
                    "Cancel"))
            {
                return;
            }

            string currentDestination = GetImportDestination(_config, key);
            if (_config != config ||
                !string.Equals(destination, currentDestination, StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    "Save configuration changed during import. Select the source again.");
            }

            Directory.CreateDirectory(Path.GetDirectoryName(destination));
            CopyAtomic(source, destination);
            _selectedPath = destination;
            RefreshEntries();
            _status = $"Imported '{key}'.";
        }

        private static string GetImportDestination(SaveConfig config, string key)
        {
            if (SaveEditorDataUtility.IsEditorBusy())
            {
                throw new InvalidOperationException(
                    "Save import is unavailable while the Editor is playing, compiling or updating.");
            }

            if (config == null)
            {
                throw new InvalidOperationException("Assign a SaveConfig before importing.");
            }

            config.Validate();
            SaveKeyValidator.Validate(key);
            return Path.Combine(config.ResolveDirectoryPath(), key + SaveConfig.FileExtension);
        }

        private static bool HasExistingSave(string destination)
        {
            return File.Exists(destination) ||
                   File.Exists(destination + SaveConfig.BackupExtension) ||
                   File.Exists(destination + SaveConfig.EditorBackupExtension) ||
                   File.Exists(destination + SaveConfig.LegacyBackupExtension);
        }

        private static void CopyAtomic(
            string source,
            string destination)
        {
            string temporary = destination + SaveConfig.EditorTemporaryExtension;
            string backup = destination + SaveConfig.EditorBackupExtension;

            try
            {
                // Stage the new bytes before changing any committed or recoverable data.
                File.Copy(source, temporary, true);

                if (File.Exists(destination))
                {
                    DeleteIfExists(backup);
                    File.Move(destination, backup);
                }

                try
                {
                    File.Move(temporary, destination);
                }
                catch
                {
                    if (!File.Exists(destination) &&
                        !Directory.Exists(destination) &&
                        File.Exists(backup))
                    {
                        File.Move(backup, destination);
                    }

                    throw;
                }

                DeleteIfExists(backup);
            }
            finally
            {
                DeleteIfExists(temporary);
            }
        }

        private void Export(SaveFileEntry entry)
        {
            string destination = EditorUtility.SaveFilePanel(
                "Export Save",
                string.Empty,
                entry.Key,
                SaveConfig.FileExtension.TrimStart('.'));
            if (string.IsNullOrEmpty(destination))
            {
                return;
            }

            File.Copy(entry.Path, destination, true);
            _status = $"Exported '{entry.Key}'.";
        }

        private void Delete(SaveFileEntry entry)
        {
            SaveConfig config = _config;
            string directory = config.ResolveDirectoryPath();
            if (!SaveEditorDataUtility.ExecuteConfirmedDeletion(config, directory,
                    () => EditorUtility.DisplayDialog("Delete Save",
                        $"Delete save '{entry.Key}'?\nConfig: {config.name}\nDirectory: {directory}\n" +
                        "This cannot be undone.", "Delete", "Cancel"),
                    () => SaveEditorDataUtility.DeleteSaveFile(config, entry.Key),
                    () => _config != config))
            {
                return;
            }
            _selectedPath = null;
            RefreshEntries();
            _status = $"Deleted '{entry.Key}'.";
        }

        private void DeleteAll()
        {
            SaveConfig config = _config;
            string directory = config.ResolveDirectoryPath();
            int count = SaveEditorDataUtility.FindSaveFiles(config).Length;
            int deleted = 0;
            if (!SaveEditorDataUtility.ExecuteConfirmedDeletion(config, directory,
                    () => EditorUtility.DisplayDialog("Delete All Saves",
                        $"Delete {count} save artifacts?\nConfig: {config.name}\nDirectory: {directory}\n" +
                        "This cannot be undone.", "Delete All", "Cancel"),
                    () => deleted = SaveEditorDataUtility.DeleteSaveFiles(config),
                    () => _config != config))
            {
                return;
            }
            _selectedPath = null;
            RefreshEntries();
            _status = $"Deleted {deleted} Editor save file(s).";
        }

        private static bool MatchesEntrySearch(
            SaveFileEntry entry,
            string search)
        {
            return entry.Key.IndexOf(
                       search,
                       StringComparison.OrdinalIgnoreCase) >= 0 ||
                   (entry.Format?.IndexOf(
                        search,
                        StringComparison.OrdinalIgnoreCase) ?? -1) >= 0;
        }

        private SaveFileEntry GetSelectedEntry()
        {
            if (string.IsNullOrEmpty(_selectedPath))
            {
                return null;
            }

            for (int index = 0; index < _entries.Count; index++)
            {
                if (string.Equals(
                        _entries[index].Path,
                        _selectedPath,
                        StringComparison.OrdinalIgnoreCase))
                {
                    return _entries[index];
                }
            }

            return null;
        }

        private static void DrawMetric(string label, string value)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField(label, MetricLabelOptions);
                EditorGUILayout.SelectableLabel(
                    value ?? "—",
                    MetricValueOptions);
            }
        }

        private static string FormatBytes(long value)
        {
            if (value < 1024L)
            {
                return value + " B";
            }

            if (value < 1024L * 1024L)
            {
                return $"{value / 1024d:0.0} KB";
            }

            return $"{value / (1024d * 1024d):0.0} MB";
        }

        private static void DeleteIfExists(string path)
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }

        [Serializable]
        private sealed class SaveEnvelopeProbe
        {
            public int FormatVersion = 0;
            public int SchemaVersion = 0;
            public string Payload = string.Empty;
            public string PayloadChecksum = string.Empty;
        }

        private sealed class SaveFileEntry
        {
            public string Key;
            public string Path;
            public long Size;
            public DateTime ModifiedUtc;
            public bool IsValid;
            public string Format;
            public string Schema;
            public string Preview;
            public string Error;
            public string Integrity;
            public GUIContent PrimaryContent;
            public GUIContent SecondaryContent;
            public GUIContent BadgeContent;
            public string SizeText;
            public string ModifiedText;

            public void RefreshDisplay()
            {
                SizeText = FormatBytes(Size);
                ModifiedText = ModifiedUtc.ToString("O");
                PrimaryContent = new GUIContent(Key, Path);
                SecondaryContent = new GUIContent(
                    $"{Format} · {SizeText}",
                    $"{Format} · {Integrity}");
                BadgeContent = new GUIContent(
                    IsValid ? string.Empty : "Error",
                    Error);
            }
        }
    }

    [CustomEditor(typeof(SaveConfig))]
    internal sealed class SaveConfigInspector : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            DrawDefaultInspector();
            serializedObject.ApplyModifiedProperties();

            SaveConfig config = (SaveConfig)target;
            EditorGUILayout.Space(8f);

            try
            {
                config.Validate();
                string directory = config.ResolveDirectoryPath();
                EditorGUILayout.HelpBox(directory, MessageType.Info);

                using (new EditorGUILayout.HorizontalScope())
                {
                    if (EditorUiLayout.CompactButton(
                            "Manager",
                            EditorUiMetrics.StandardActionWidth,
                            "Open Save Manager."))
                    {
                        SaveManagerWindow.Open(config);
                    }

                    if (EditorUiLayout.CompactButton(
                            "Reveal",
                            EditorUiMetrics.StandardActionWidth,
                            "Reveal the save folder."))
                    {
                        SaveEditorDataUtility.RevealSaveDirectory(config);
                    }
                }
            }
            catch (Exception exception)
            {
                EditorGUILayout.HelpBox(
                    exception.Message,
                    MessageType.Error);
            }
        }
    }
}
