using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;
using UnityArchitect.Platforms.Unity.Save;
using UnityArchitect.Systems.Save;

namespace UnityArchitect.Platforms.Unity.Save.Editor
{
    public sealed partial class SaveManagerWindow : EditorWindow
    {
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
                        throw new InvalidDataException("Save envelope payload is empty.");
                    }

                    if (envelope.FormatVersion == SaveEnvelopeFormat.Current)
                    {
                        ValidateChecksum(payload, envelope.PayloadChecksum);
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

        private static void ValidateEnvelope(SaveEnvelopeProbe envelope)
        {
            if (!SaveEnvelopeFormat.IsSupported(envelope.FormatVersion))
            {
                throw new InvalidDataException(
                    $"Save envelope format {envelope.FormatVersion} is " +
                    "unsupported.");
            }

            if (envelope.SchemaVersion < 0)
            {
                throw new InvalidDataException("Save envelope schema version cannot be negative.");
            }

            if (string.IsNullOrWhiteSpace(envelope.Payload))
            {
                throw new InvalidDataException("Save envelope payload is missing.");
            }
        }

        private static void ValidateChecksum(byte[] payload, string expectedChecksum)
        {
            if (string.IsNullOrWhiteSpace(expectedChecksum))
            {
                throw new InvalidDataException("Save envelope checksum is missing.");
            }

            string actualChecksum = SaveEnvelopeFormat.ComputeChecksum(payload);

            if (!string.Equals(actualChecksum, expectedChecksum, StringComparison.Ordinal))
            {
                throw new InvalidDataException("Save payload checksum does not match.");
            }
        }

        private void ImportSave()
        {
            string source = EditorUtility.OpenFilePanel("Import Save", string.Empty, "save");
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

        private static void CopyAtomic(string source, string destination)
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

        private static bool MatchesEntrySearch(SaveFileEntry entry, string search)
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
                if (string.Equals(_entries[index].Path, _selectedPath, StringComparison.OrdinalIgnoreCase))
                {
                    return _entries[index];
                }
            }

            return null;
        }

        private static void DeleteIfExists(string path)
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }

        private void CreateSaveConfig()
        {
            if (EditorUiProperty.IsAuthoringBusy())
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

            Undo.RegisterCreatedObjectUndo(config, "Create Save Config");
            AssetDatabase.SaveAssets();

            SaveEditorDataUtility.SetActiveConfig(config);
            _config = config;
            _selectedPath = null;
            RefreshEntries();
            _status = $"Created SaveConfig at '{assetPath}'.";
            Selection.activeObject = config;
            EditorGUIUtility.PingObject(config);
        }
    }
}
