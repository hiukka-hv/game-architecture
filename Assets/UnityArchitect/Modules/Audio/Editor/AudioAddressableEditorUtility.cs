using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEditorInternal;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.Audio.Editor
{
    /// <summary>Editor helpers that register audio clips as Addressables entries and cache them.</summary>
    [InitializeOnLoad]
    public static partial class AudioAddressableEditorUtility
    {
        private static AudioEntryInfo[] _cachedEntries;
        private static Dictionary<string, int> _cachedEntryMatchCounts;
        private static bool _entryRefreshScheduled;

        internal static int EntryDiscoveryCount { get; private set; }

        static AudioAddressableEditorUtility()
        {
            EditorApplication.projectChanged += InvalidateEntryCache;
            Undo.undoRedoPerformed += InvalidateEntryCache;
            AddressableAssetSettings.OnModificationGlobal +=
                HandleAddressablesModification;
            ScheduleEntryCacheRefresh();
        }

        public static AddressableAssetSettings CreateDefaultSettings()
        {
            EnsureEditorCanMutate();

            AddressableAssetSettings existing =
                AddressableAssetSettingsDefaultObject.Settings;
            if (existing != null)
            {
                return existing;
            }

            AddressableAssetSettings settings =
                AddressableAssetSettingsDefaultObject.GetSettings(true);
            if (settings == null)
            {
                throw new InvalidOperationException("Addressables did not create its default settings asset.");
            }

            AssetDatabase.SaveAssets();
            InvalidateEntryCache();
            Selection.activeObject = settings;
            EditorGUIUtility.PingObject(settings);
            return settings;
        }

        public static AudioFolderPreview PreviewFolder(
            DefaultAsset folder,
            AddressableAssetGroup group,
            string addressPrefix,
            ExistingAudioEntryPolicy existingPolicy)
        {
            return PreviewFolder(AddressableAssetSettingsDefaultObject.Settings, folder, group, addressPrefix, existingPolicy);
        }

        internal static AudioFolderPreview PreviewFolder(
            AddressableAssetSettings settings,
            DefaultAsset folder,
            AddressableAssetGroup group,
            string addressPrefix,
            ExistingAudioEntryPolicy existingPolicy)
        {
            var issues = new List<string>();
            var entries = new List<AudioFolderEntryPreview>();

            string inputError = ValidatePreviewInputs(
                settings,
                folder,
                group,
                addressPrefix,
                existingPolicy,
                out string folderPath,
                out string prefix);

            if (inputError != null)
            {
                issues.Add(inputError);
                return new AudioFolderPreview(entries, issues);
            }

            List<string> assetPaths = CollectAudioAssetPaths(folderPath);
            var plannedAddresses = new Dictionary<string, string>(StringComparer.Ordinal);
            Dictionary<string, List<AddressableAssetEntry>> addressIndex = BuildAddressIndex(settings);

            for (int index = 0; index < assetPaths.Count; index++)
            {
                AudioFolderEntryPreview entry = PlanEntry(
                    settings,
                    group,
                    existingPolicy,
                    folderPath,
                    prefix,
                    assetPaths[index],
                    addressIndex,
                    plannedAddresses,
                    issues);

                if (entry != null)
                {
                    entries.Add(entry);
                }
            }

            if (entries.Count == 0)
            {
                issues.Add($"Folder '{folderPath}' contains no AudioClip assets.");
            }

            return new AudioFolderPreview(entries, issues);
        }

        /// <summary>Returns the first problem with the request, or null when the preview can be planned.</summary>
        private static string ValidatePreviewInputs(
            AddressableAssetSettings settings,
            DefaultAsset folder,
            AddressableAssetGroup group,
            string addressPrefix,
            ExistingAudioEntryPolicy existingPolicy,
            out string folderPath,
            out string prefix)
        {
            folderPath = null;
            prefix = null;

            if (settings == null)
            {
                return "AddressableAssetSettings is not configured.";
            }

            if (!IsWritableGroup(settings, group))
            {
                return "Select a writable Addressables group.";
            }

            if (!Enum.IsDefined(typeof(ExistingAudioEntryPolicy), existingPolicy))
            {
                return "Unsupported existing audio entry policy.";
            }

            folderPath = AssetDatabase.GetAssetPath(folder);

            if (string.IsNullOrEmpty(folderPath) ||
                !AssetDatabase.IsValidFolder(folderPath) ||
                !(folderPath == "Assets" || folderPath.StartsWith("Assets/", StringComparison.Ordinal)))
            {
                return "Select a folder inside the project's Assets folder.";
            }

            prefix = NormalizeAddressPrefix(addressPrefix);
            return string.IsNullOrEmpty(prefix) ? "Address prefix cannot be empty." : null;
        }

        private static List<string> CollectAudioAssetPaths(string folderPath)
        {
            string[] guids = AssetDatabase.FindAssets("t:AudioClip", new[] { folderPath });
            var assetPaths = new List<string>(guids.Length);

            for (int index = 0; index < guids.Length; index++)
            {
                string assetPath = AssetDatabase.GUIDToAssetPath(guids[index]);

                if (!string.IsNullOrEmpty(assetPath))
                {
                    assetPaths.Add(assetPath);
                }
            }

            assetPaths.Sort(
                (left, right) =>
                {
                    int comparison = StringComparer.OrdinalIgnoreCase.Compare(left, right);
                    return comparison != 0 ? comparison : StringComparer.Ordinal.Compare(left, right);
                });
            return assetPaths;
        }

        /// <summary>Plans what to do with one clip, adding every problem it finds to the issue list.</summary>
        private static AudioFolderEntryPreview PlanEntry(
            AddressableAssetSettings settings,
            AddressableAssetGroup group,
            ExistingAudioEntryPolicy existingPolicy,
            string folderPath,
            string prefix,
            string assetPath,
            Dictionary<string, List<AddressableAssetEntry>> addressIndex,
            Dictionary<string, string> plannedAddresses,
            List<string> issues)
        {
            if (!(AssetDatabase.LoadMainAssetAtPath(assetPath) is AudioClip clip))
            {
                return null;
            }

            string guid = AssetDatabase.AssetPathToGUID(assetPath);
            AddressableAssetEntry existing = settings.FindAssetEntry(guid);
            bool rebuildAddress = existingPolicy == ExistingAudioEntryPolicy.RebuildAddressAndMove;
            string address = existing != null && !rebuildAddress
                ? existing.address
                : BuildFolderAddress(folderPath, assetPath, prefix);
            AudioFolderEntryAction action = ResolveFolderAction(existing, group, address, existingPolicy);

            if (action != AudioFolderEntryAction.Keep)
            {
                AddIssueIfInvalid(issues, () => ValidateWritableSource(settings, existing));
            }

            if (string.IsNullOrWhiteSpace(address))
            {
                issues.Add($"AudioClip '{assetPath}' has an empty address.");
            }
            else
            {
                AddIssueIfInvalid(issues, () => ValidateUniqueAddress(addressIndex, guid, address));
                PlanAddress(plannedAddresses, address, assetPath, issues);
            }

            return new AudioFolderEntryPreview(
                guid,
                assetPath,
                address,
                existing?.parentGroup?.Name ?? string.Empty,
                action,
                clip);
        }

        private static void AddIssueIfInvalid(List<string> issues, Action validation)
        {
            try
            {
                validation();
            }
            catch (InvalidOperationException exception)
            {
                issues.Add(exception.Message);
            }
        }

        private static void PlanAddress(
            Dictionary<string, string> plannedAddresses,
            string address,
            string assetPath,
            List<string> issues)
        {
            if (plannedAddresses.TryGetValue(address, out string previousPath) &&
                !string.Equals(previousPath, assetPath, StringComparison.Ordinal))
            {
                issues.Add($"Generated address '{address}' is shared by '{previousPath}' and '{assetPath}'.");
            }
            else
            {
                plannedAddresses[address] = assetPath;
            }
        }

        private static string BuildFolderAddress(string folderPath, string assetPath, string prefix)
        {
            string relativePath = assetPath.Substring(folderPath.Length)
                .TrimStart('/');
            string withoutExtension = Path.ChangeExtension(relativePath, null)
                .Replace('\\', '/');
            return $"{prefix}/{withoutExtension}";
        }

        private static string NormalizeAddressPrefix(string prefix)
        {
            return (prefix ?? string.Empty)
                .Trim()
                .Replace('\\', '/')
                .Trim('/');
        }

        private static AudioFolderEntryAction ResolveFolderAction(
            AddressableAssetEntry existing,
            AddressableAssetGroup targetGroup,
            string targetAddress,
            ExistingAudioEntryPolicy policy)
        {
            if (existing == null)
            {
                return AudioFolderEntryAction.Register;
            }

            switch (policy)
            {
                case ExistingAudioEntryPolicy.Keep:
                    return AudioFolderEntryAction.Keep;
                case ExistingAudioEntryPolicy.MoveToSelectedGroup:
                    return existing.parentGroup == targetGroup
                        ? AudioFolderEntryAction.Keep
                        : AudioFolderEntryAction.Move;
                case ExistingAudioEntryPolicy.RebuildAddressAndMove:
                    return existing.parentGroup == targetGroup &&
                           string.Equals(existing.address, targetAddress, StringComparison.Ordinal)
                        ? AudioFolderEntryAction.Keep
                        : AudioFolderEntryAction.RebuildAndMove;
                default:
                    throw new ArgumentOutOfRangeException(nameof(policy), policy, "Unsupported existing audio entry policy.");
            }
        }

        private static bool IsWritableGroup(AddressableAssetSettings settings, AddressableAssetGroup group)
        {
            return group != null && settings.groups.Contains(group) && !group.ReadOnly;
        }

        private static void ValidateWritableSource(AddressableAssetSettings settings, AddressableAssetEntry entry)
        {
            if (entry != null && (entry.ReadOnly || !IsWritableGroup(settings, entry.parentGroup)))
            {
                throw new InvalidOperationException($"Audio entry '{entry.address}' belongs to a read-only or invalid source.");
            }
        }

        private static void EnsureEditorCanMutate()
        {
            if (EditorUiProperty.IsAuthoringBusy())
            {
                throw new InvalidOperationException(
                    "Wait for the Editor to be idle and exit Play Mode before changing Addressables audio entries.");
            }
        }
    }

    /// <summary>Snapshot of one Addressables audio entry.</summary>
    public sealed class AudioEntryInfo
    {
        public string Address { get; }
        public string GroupName { get; }
        public string AssetPath { get; }
        public AudioClip Clip { get; }

        public AudioEntryInfo(string address, string groupName, string assetPath, AudioClip clip)
        {
            Address = address;
            GroupName = groupName;
            AssetPath = assetPath;
            Clip = clip;
        }
    }

    /// <summary>How folder registration treats clips that already have an Addressables entry.</summary>
    public enum ExistingAudioEntryPolicy
    {
        Keep = 0,
        MoveToSelectedGroup = 1,
        RebuildAddressAndMove = 2
    }

    /// <summary>What folder registration will do with a clip.</summary>
    public enum AudioFolderEntryAction
    {
        Keep = 0,
        Register = 1,
        Move = 2,
        RebuildAndMove = 3
    }

    /// <summary>Planned registration of one clip in a folder.</summary>
    public sealed class AudioFolderEntryPreview
    {
        public string Guid { get; }
        public string AssetPath { get; }
        public string Address { get; }
        public string CurrentGroupName { get; }
        public AudioFolderEntryAction Action { get; }
        public AudioClip Clip { get; }

        public AudioFolderEntryPreview(
            string guid,
            string assetPath,
            string address,
            string currentGroupName,
            AudioFolderEntryAction action,
            AudioClip clip)
        {
            Guid = guid;
            AssetPath = assetPath;
            Address = address;
            CurrentGroupName = currentGroupName;
            Action = action;
            Clip = clip;
        }
    }

    /// <summary>Planned folder registration: entries to change and issues that block it.</summary>
    public sealed class AudioFolderPreview
    {
        public IReadOnlyList<AudioFolderEntryPreview> Entries { get; }
        public IReadOnlyList<string> Issues { get; }
        public int RegisterCount { get; }
        public int MoveCount { get; }
        public int RebuildCount { get; }
        public int KeepCount { get; }

        public AudioFolderPreview(IReadOnlyList<AudioFolderEntryPreview> entries, IReadOnlyList<string> issues)
        {
            Entries = entries ??
                throw new ArgumentNullException(nameof(entries));
            Issues = issues ??
                throw new ArgumentNullException(nameof(issues));

            for (int index = 0; index < Entries.Count; index++)
            {
                switch (Entries[index].Action)
                {
                    case AudioFolderEntryAction.Register:
                        RegisterCount++;
                        break;
                    case AudioFolderEntryAction.Move:
                        MoveCount++;
                        break;
                    case AudioFolderEntryAction.RebuildAndMove:
                        RebuildCount++;
                        break;
                    default:
                        KeepCount++;
                        break;
                }
            }
        }
    }

    /// <summary>Outcome of a folder registration.</summary>
    public sealed class AudioFolderRegistrationResult
    {
        public int Registered { get; }
        public int Moved { get; }
        public int Rebuilt { get; }
        public int Skipped { get; }

        public AudioFolderRegistrationResult(int registered, int moved, int rebuilt, int skipped)
        {
            Registered = registered;
            Moved = moved;
            Rebuilt = rebuilt;
            Skipped = skipped;
        }
    }
}
