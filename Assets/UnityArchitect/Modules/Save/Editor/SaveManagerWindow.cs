using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Save;
using UnityArchitect.Systems.Save;

namespace UnityArchitect.Platforms.Unity.Save.Editor
{
    public sealed class SaveManagerWindow : EditorWindow
    {
        private static readonly UTF8Encoding StrictUtf8 =
            new UTF8Encoding(false, true);

        private readonly List<SaveFileEntry> _entries =
            new List<SaveFileEntry>();

        private SaveConfig _config;
        private Vector2 _listScroll;
        private Vector2 _previewScroll;
        private string _search = string.Empty;
        private string _selectedPath;
        private string _status = "Ready";

        [MenuItem("Tools/Unity Architect/Save/Save Manager")]
        public static void Open()
        {
            SaveManagerWindow window =
                GetWindow<SaveManagerWindow>();
            window.titleContent = new GUIContent("Save Manager");
            window.minSize = new Vector2(720f, 460f);
            window.Show();
        }

        public static void Open(SaveConfig config)
        {
            SaveManagerWindow window =
                GetWindow<SaveManagerWindow>();
            window.titleContent = new GUIContent("Save Manager");
            window.minSize = new Vector2(720f, 460f);
            window._config = config;
            window._selectedPath = null;
            window.RefreshEntries();
            window.Show();
        }

        private void OnEnable()
        {
            titleContent = new GUIContent("Save Manager");
            minSize = new Vector2(720f, 460f);
            _config = _config != null
                ? _config
                : FindDefaultConfig();
            RefreshEntries();
        }

        private void OnGUI()
        {
            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField(
                "Local Save Manager",
                EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "This window manages saves under this project's Editor " +
                "persistentDataPath. Mutating actions are disabled during " +
                "Play Mode.",
                MessageType.Info);

            SaveConfig nextConfig =
                (SaveConfig)EditorGUILayout.ObjectField(
                    "Save Config",
                    _config,
                    typeof(SaveConfig),
                    false);
            if (nextConfig != _config)
            {
                _config = nextConfig;
                _selectedPath = null;
                RefreshEntries();
            }

            if (_config == null)
            {
                EditorGUILayout.HelpBox(
                    "Assign or create a SaveConfig asset.",
                    MessageType.Warning);

                bool editorBusy =
                    EditorApplication.isPlayingOrWillChangePlaymode ||
                    EditorApplication.isCompiling ||
                    EditorApplication.isUpdating;

                using (new EditorGUI.DisabledScope(editorBusy))
                {
                    if (GUILayout.Button(
                            "Create Save Config…",
                            GUILayout.Height(30f)))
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
            DrawSearch();

            using (new EditorGUILayout.HorizontalScope())
            {
                DrawEntryList();
                DrawSelectedEntry();
            }

            EditorGUILayout.Space(4f);
            EditorGUILayout.LabelField(
                _status,
                EditorStyles.miniLabel);
        }

        private void DrawDirectoryToolbar()
        {
            string directory = _config.ResolveDirectoryPath();
            EditorGUILayout.SelectableLabel(
                directory,
                EditorStyles.textField,
                GUILayout.Height(20f));

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Refresh", GUILayout.Height(28f)))
                {
                    RefreshEntries();
                }

                if (GUILayout.Button("Reveal Folder", GUILayout.Height(28f)))
                {
                    Directory.CreateDirectory(directory);
                    EditorUtility.RevealInFinder(directory);
                }

                GUI.enabled = !EditorApplication.isPlayingOrWillChangePlaymode;
                if (GUILayout.Button("Import Save…", GUILayout.Height(28f)))
                {
                    ImportSave();
                }

                GUI.enabled = _entries.Count > 0 &&
                              !EditorApplication.isPlayingOrWillChangePlaymode;
                if (GUILayout.Button(
                        "Delete All…",
                        GUILayout.Width(105f),
                        GUILayout.Height(28f)))
                {
                    DeleteAll();
                }

                GUI.enabled = true;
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

            SaveConfig existing = FindDefaultConfig();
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

            _config = config;
            _selectedPath = null;
            RefreshEntries();
            _status = $"Created SaveConfig at '{assetPath}'.";
            Selection.activeObject = config;
            EditorGUIUtility.PingObject(config);
        }

        private void DrawSearch()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                _search = EditorGUILayout.TextField(
                    _search ?? string.Empty,
                    EditorStyles.toolbarSearchField,
                    GUILayout.Height(23f));

                if (GUILayout.Button(
                        "Clear",
                        EditorStyles.toolbarButton,
                        GUILayout.Width(52f),
                        GUILayout.Height(23f)))
                {
                    _search = string.Empty;
                    GUI.FocusControl(null);
                }
            }

            EditorGUILayout.Space(5f);
        }

        private void DrawEntryList()
        {
            using (new EditorGUILayout.VerticalScope(
                       GUILayout.Width(270f)))
            {
                EditorGUILayout.LabelField(
                    $"Slots ({_entries.Count})",
                    EditorStyles.boldLabel);
                _listScroll = EditorGUILayout.BeginScrollView(_listScroll);

                int visible = 0;
                for (int index = 0; index < _entries.Count; index++)
                {
                    SaveFileEntry entry = _entries[index];
                    if (!MatchesSearch(entry))
                    {
                        continue;
                    }

                    bool selected = string.Equals(
                        _selectedPath,
                        entry.Path,
                        StringComparison.OrdinalIgnoreCase);
                    GUIStyle style = selected
                        ? EditorStyles.miniButtonMid
                        : EditorStyles.miniButton;
                    string label = entry.IsValid
                        ? $"{entry.Key}  ·  {FormatBytes(entry.Size)}"
                        : $"⚠ {entry.Key}";

                    if (GUILayout.Button(
                            label,
                            style,
                            GUILayout.Height(30f)))
                    {
                        _selectedPath = entry.Path;
                        _previewScroll = Vector2.zero;
                    }

                    visible++;
                }

                if (visible == 0)
                {
                    EditorGUILayout.HelpBox(
                        "No save slots found.",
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
                DrawMetric("Size", FormatBytes(entry.Size));
                DrawMetric("Modified UTC", entry.ModifiedUtc.ToString("O"));
                DrawMetric("Integrity", entry.Integrity);

                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Export…", GUILayout.Height(28f)))
                    {
                        Export(entry);
                    }

                    GUI.enabled = entry.IsValid;
                    if (GUILayout.Button("Copy JSON", GUILayout.Height(28f)))
                    {
                        EditorGUIUtility.systemCopyBuffer = entry.Preview;
                        _status = $"Copied JSON for '{entry.Key}'.";
                    }

                    GUI.enabled = !EditorApplication.isPlayingOrWillChangePlaymode;
                    if (GUILayout.Button(
                            "Delete…",
                            GUILayout.Width(86f),
                            GUILayout.Height(28f)))
                    {
                        Delete(entry);
                    }

                    GUI.enabled = true;
                }

                EditorGUILayout.LabelField("Payload Preview", EditorStyles.boldLabel);
                _previewScroll = EditorGUILayout.BeginScrollView(_previewScroll);
                EditorGUILayout.TextArea(
                    entry.Preview ?? string.Empty,
                    GUILayout.ExpandHeight(true));
                EditorGUILayout.EndScrollView();
            }
        }

        private void RefreshEntries()
        {
            _entries.Clear();

            if (_config == null)
            {
                _status = "No SaveConfig selected.";
                return;
            }

            try
            {
                _config.Validate();
                string directory = _config.ResolveDirectoryPath();
                if (!Directory.Exists(directory))
                {
                    _status = "Save directory does not exist yet.";
                    return;
                }

                string[] paths = Directory.GetFiles(
                    directory,
                    "*" + SaveConfig.FileExtension,
                    SearchOption.TopDirectoryOnly);
                Array.Sort(paths, StringComparer.OrdinalIgnoreCase);

                for (int index = 0; index < paths.Length; index++)
                {
                    _entries.Add(InspectFile(paths[index]));
                }

                if (GetSelectedEntry() == null)
                {
                    _selectedPath = _entries.Count == 0
                        ? null
                        : _entries[0].Path;
                }

                _status = $"Loaded {_entries.Count} save slot(s).";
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

            string directory = _config.ResolveDirectoryPath();
            Directory.CreateDirectory(directory);
            string destination = Path.Combine(
                directory,
                key + SaveConfig.FileExtension);

            if (File.Exists(destination) &&
                !EditorUtility.DisplayDialog(
                    "Replace Save",
                    $"Replace existing save '{key}'?",
                    "Replace",
                    "Cancel"))
            {
                return;
            }

            CopyAtomic(source, destination);
            _selectedPath = destination;
            RefreshEntries();
            _status = $"Imported '{key}'.";
        }

        private static void CopyAtomic(
            string source,
            string destination)
        {
            string temporary = destination + ".editor.tmp";
            string backup = destination + ".editor.backup";
            DeleteIfExists(temporary);
            DeleteIfExists(backup);

            try
            {
                File.Copy(source, temporary, true);

                if (File.Exists(destination))
                {
                    File.Move(destination, backup);
                }

                try
                {
                    File.Move(temporary, destination);
                    DeleteIfExists(backup);
                }
                catch
                {
                    DeleteIfExists(destination);
                    if (File.Exists(backup))
                    {
                        File.Move(backup, destination);
                    }

                    throw;
                }
            }
            finally
            {
                DeleteIfExists(temporary);

                if (File.Exists(destination))
                {
                    DeleteIfExists(backup);
                }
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
            if (!EditorUtility.DisplayDialog(
                    "Delete Save",
                    $"Delete save '{entry.Key}'? This cannot be undone.",
                    "Delete",
                    "Cancel"))
            {
                return;
            }

            File.Delete(entry.Path);
            _selectedPath = null;
            RefreshEntries();
            _status = $"Deleted '{entry.Key}'.";
        }

        private void DeleteAll()
        {
            if (!EditorUtility.DisplayDialog(
                    "Delete All Saves",
                    $"Delete all {_entries.Count} Editor save slots? " +
                    "This cannot be undone.",
                    "Delete All",
                    "Cancel"))
            {
                return;
            }

            for (int index = 0; index < _entries.Count; index++)
            {
                File.Delete(_entries[index].Path);
            }

            _selectedPath = null;
            RefreshEntries();
            _status = "Deleted all Editor save slots.";
        }

        private bool MatchesSearch(SaveFileEntry entry)
        {
            return string.IsNullOrWhiteSpace(_search) ||
                   entry.Key.IndexOf(
                       _search.Trim(),
                       StringComparison.OrdinalIgnoreCase) >= 0;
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

        private static SaveConfig FindDefaultConfig()
        {
            string[] guids = AssetDatabase.FindAssets("t:SaveConfig");
            if (guids.Length == 0)
            {
                return null;
            }

            Array.Sort(guids, StringComparer.Ordinal);
            return AssetDatabase.LoadAssetAtPath<SaveConfig>(
                AssetDatabase.GUIDToAssetPath(guids[0]));
        }

        private static void DrawMetric(string label, string value)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField(label, GUILayout.Width(110f));
                EditorGUILayout.SelectableLabel(
                    value ?? "—",
                    GUILayout.Height(18f));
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

                if (GUILayout.Button("Open Save Manager", GUILayout.Height(30f)))
                {
                    SaveManagerWindow.Open(config);
                }

                if (GUILayout.Button("Reveal Save Folder", GUILayout.Height(30f)))
                {
                    Directory.CreateDirectory(directory);
                    EditorUtility.RevealInFinder(directory);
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
