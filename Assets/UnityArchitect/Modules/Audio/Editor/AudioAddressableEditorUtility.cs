using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEditorInternal;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Audio.Editor
{
    [InitializeOnLoad]
    public static class AudioAddressableEditorUtility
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

        public static AudioEntryInfo Register(AudioClip clip, AddressableAssetGroup group, string address)
        {
            return Register(AddressableAssetSettingsDefaultObject.Settings, clip, group, address);
        }

        internal static AudioEntryInfo Register(AddressableAssetSettings settings, AudioClip clip, AddressableAssetGroup group, string address)
        {
            EnsureEditorCanMutate();
            if (clip == null)
            {
                throw new InvalidOperationException("Select an AudioClip asset before registering it.");
            }

            if (settings == null)
            {
                throw new InvalidOperationException("AddressableAssetSettings is not configured.");
            }

            if (!IsWritableGroup(settings, group))
            {
                throw new InvalidOperationException("Select a writable Addressables group.");
            }

            string assetPath = AssetDatabase.GetAssetPath(clip);
            AudioClip asset = AssetDatabase.LoadMainAssetAtPath(assetPath) as AudioClip;
            if (asset == null || asset != clip)
            {
                throw new InvalidOperationException("Select a saved main AudioClip asset, not a scene object or subasset.");
            }

            string guid = AssetDatabase.AssetPathToGUID(assetPath);
            string validAddress = (address ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(guid) || string.IsNullOrEmpty(validAddress))
            {
                throw new InvalidOperationException("Audio asset GUID and address must not be empty.");
            }

            ValidateUniqueAddress(BuildAddressIndex(settings), guid, validAddress);
            AddressableAssetEntry existing = settings.FindAssetEntry(guid);
            bool unchanged = existing != null && existing.parentGroup == group &&
                string.Equals(existing.address, validAddress, StringComparison.Ordinal);
            if (!unchanged)
            {
                ValidateWritableSource(settings, existing);
                var groups = new HashSet<AddressableAssetGroup> { group };
                if (existing?.parentGroup != null)
                {
                    groups.Add(existing.parentGroup);
                }

                ExecuteRegistration(settings, groups, "Register Addressable Audio", () =>
                {
                    existing = settings.CreateOrMoveEntry(guid, group, false, true);
                    if (existing == null)
                    {
                        throw new InvalidOperationException($"Failed to make '{assetPath}' Addressable.");
                    }

                    existing.SetAddress(validAddress, true);
                });
            }

            return new AudioEntryInfo(existing.address, existing.parentGroup?.Name ?? string.Empty, assetPath, asset);
        }

        public static AudioFolderPreview PreviewFolder(DefaultAsset folder, AddressableAssetGroup group, string addressPrefix, ExistingAudioEntryPolicy existingPolicy)
        {
            return PreviewFolder(AddressableAssetSettingsDefaultObject.Settings, folder, group, addressPrefix, existingPolicy);
        }

        internal static AudioFolderPreview PreviewFolder(AddressableAssetSettings settings, DefaultAsset folder, AddressableAssetGroup group, string addressPrefix, ExistingAudioEntryPolicy existingPolicy)
        {
            var issues = new List<string>();
            var entries = new List<AudioFolderEntryPreview>();

            if (settings == null)
            {
                issues.Add("AddressableAssetSettings is not configured.");
                return new AudioFolderPreview(entries, issues);
            }

            if (!IsWritableGroup(settings, group))
            {
                issues.Add("Select a writable Addressables group.");
                return new AudioFolderPreview(entries, issues);
            }

            if (!Enum.IsDefined(typeof(ExistingAudioEntryPolicy), existingPolicy))
            {
                issues.Add("Unsupported existing audio entry policy.");
                return new AudioFolderPreview(entries, issues);
            }

            string folderPath = AssetDatabase.GetAssetPath(folder);
            if (string.IsNullOrEmpty(folderPath) || !AssetDatabase.IsValidFolder(folderPath) ||
                !(folderPath == "Assets" || folderPath.StartsWith("Assets/", StringComparison.Ordinal)))
            {
                issues.Add("Select a folder inside the project's Assets folder.");
                return new AudioFolderPreview(entries, issues);
            }

            string prefix = NormalizeAddressPrefix(addressPrefix);
            if (string.IsNullOrEmpty(prefix))
            {
                issues.Add("Address prefix cannot be empty.");
                return new AudioFolderPreview(entries, issues);
            }

            string[] guids = AssetDatabase.FindAssets(
                "t:AudioClip",
                new[] { folderPath });
            var assetPaths = new List<string>(guids.Length);

            for (int index = 0; index < guids.Length; index++)
            {
                string assetPath = AssetDatabase.GUIDToAssetPath(guids[index]);
                if (!string.IsNullOrEmpty(assetPath))
                {
                    assetPaths.Add(assetPath);
                }
            }

            assetPaths.Sort((left, right) =>
            {
                int comparison = StringComparer.OrdinalIgnoreCase.Compare(left, right);
                return comparison != 0 ? comparison : StringComparer.Ordinal.Compare(left, right);
            });
            var plannedAddresses = new Dictionary<string, string>(StringComparer.Ordinal);
            Dictionary<string, List<AddressableAssetEntry>> addressIndex = BuildAddressIndex(settings);

            for (int index = 0; index < assetPaths.Count; index++)
            {
                string assetPath = assetPaths[index];
                AudioClip clip = AssetDatabase.LoadMainAssetAtPath(assetPath) as AudioClip;
                if (clip == null)
                {
                    continue;
                }

                string guid = AssetDatabase.AssetPathToGUID(assetPath);
                AddressableAssetEntry existing = settings.FindAssetEntry(guid);
                bool rebuildAddress =
                    existingPolicy ==
                    ExistingAudioEntryPolicy.RebuildAddressAndMove;
                string address = existing != null && !rebuildAddress
                    ? existing.address
                    : BuildFolderAddress(folderPath, assetPath, prefix);
                AudioFolderEntryAction action = ResolveFolderAction(existing, group, address, existingPolicy);

                if (action != AudioFolderEntryAction.Keep)
                {
                    try
                    {
                        ValidateWritableSource(settings, existing);
                    }
                    catch (InvalidOperationException exception)
                    {
                        issues.Add(exception.Message);
                    }
                }

                if (string.IsNullOrWhiteSpace(address))
                {
                    issues.Add($"AudioClip '{assetPath}' has an empty address.");
                }
                else
                {
                    try
                    {
                        ValidateUniqueAddress(addressIndex, guid, address);
                    }
                    catch (InvalidOperationException exception)
                    {
                        issues.Add(exception.Message);
                    }

                    if (plannedAddresses.TryGetValue(address, out string previousPath) &&
                        !string.Equals(previousPath, assetPath, StringComparison.Ordinal))
                    {
                        issues.Add(
                            $"Generated address '{address}' is shared by " +
                            $"'{previousPath}' and '{assetPath}'.");
                    }
                    else
                    {
                        plannedAddresses[address] = assetPath;
                    }
                }

                entries.Add(new AudioFolderEntryPreview(guid, assetPath, address, existing?.parentGroup?.Name ?? string.Empty, action, clip));
            }

            if (entries.Count == 0)
            {
                issues.Add($"Folder '{folderPath}' contains no AudioClip assets.");
            }

            return new AudioFolderPreview(entries, issues);
        }

        public static AudioFolderRegistrationResult RegisterFolder(DefaultAsset folder, AddressableAssetGroup group, string addressPrefix, ExistingAudioEntryPolicy existingPolicy)
        {
            return RegisterFolder(AddressableAssetSettingsDefaultObject.Settings, folder, group, addressPrefix, existingPolicy);
        }

        internal static AudioFolderRegistrationResult RegisterFolder(AddressableAssetSettings settings, DefaultAsset folder, AddressableAssetGroup group, string addressPrefix, ExistingAudioEntryPolicy existingPolicy)
        {
            EnsureEditorCanMutate();
            AudioFolderPreview preview = PreviewFolder(settings, folder, group, addressPrefix, existingPolicy);
            if (preview.Issues.Count > 0)
            {
                throw new InvalidOperationException(string.Join(Environment.NewLine, preview.Issues));
            }

            if (preview.RegisterCount + preview.MoveCount + preview.RebuildCount == 0)
            {
                return new AudioFolderRegistrationResult(0, 0, 0, preview.KeepCount);
            }

            var groups = new HashSet<AddressableAssetGroup> { group };
            foreach (AudioFolderEntryPreview plan in preview.Entries)
            {
                if (plan.Action == AudioFolderEntryAction.Keep)
                {
                    continue;
                }

                AddressableAssetEntry existing = settings.FindAssetEntry(plan.Guid);
                ValidateWritableSource(settings, existing);
                if (existing?.parentGroup != null)
                {
                    groups.Add(existing.parentGroup);
                }
            }

            ExecuteRegistration(settings, groups, "Register Addressable Audio Folder", () =>
            {
                foreach (AudioFolderEntryPreview plan in preview.Entries)
                {
                    if (plan.Action == AudioFolderEntryAction.Keep)
                    {
                        continue;
                    }

                    AddressableAssetEntry entry = settings.CreateOrMoveEntry(plan.Guid, group, false, true);
                    if (entry == null)
                    {
                        throw new InvalidOperationException($"Failed to make '{plan.AssetPath}' Addressable.");
                    }

                    if (!string.Equals(entry.address, plan.Address, StringComparison.Ordinal))
                    {
                        entry.SetAddress(plan.Address, true);
                    }
                }
            });

            return new AudioFolderRegistrationResult(preview.RegisterCount, preview.MoveCount, preview.RebuildCount, preview.KeepCount);
        }

        internal static void ExecuteRegistration(AddressableAssetSettings settings, IEnumerable<AddressableAssetGroup> groups, string undoName, Action mutation)
        {
            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(undoName);
            Undo.RegisterCompleteObjectUndo(settings, undoName);
            foreach (AddressableAssetGroup group in groups)
            {
                Undo.RegisterCompleteObjectUndo(group, undoName);
            }

            try
            {
                mutation();
                SaveRegistrationAssets(settings, groups);
                Undo.CollapseUndoOperations(undoGroup);
            }
            catch (Exception mutationFailure)
            {
                try
                {
                    Undo.RevertAllDownToGroup(undoGroup);
                    SaveRegistrationAssets(settings, groups);
                }
                catch (Exception rollbackFailure)
                {
                    throw new AggregateException("Audio registration and Undo recovery both failed.", mutationFailure, rollbackFailure);
                }

                throw;
            }
            finally
            {
                InvalidateEntryCache();
            }
        }

        private static void SaveRegistrationAssets(AddressableAssetSettings settings, IEnumerable<AddressableAssetGroup> groups)
        {
            EditorUtility.SetDirty(settings);
            foreach (AddressableAssetGroup group in groups)
            {
                EditorUtility.SetDirty(group);
                AssetDatabase.SaveAssetIfDirty(group);
            }

            AssetDatabase.SaveAssetIfDirty(settings);
        }

        public static void CollectEntries(List<AudioEntryInfo> entries, List<string> issues)
        {
            CollectEntries(AddressableAssetSettingsDefaultObject.Settings, entries, issues);
        }

        internal static void CollectEntries(AddressableAssetSettings settings, List<AudioEntryInfo> entries, List<string> issues)
        {
            if (entries == null)
            {
                throw new ArgumentNullException(nameof(entries));
            }

            if (issues == null)
            {
                throw new ArgumentNullException(nameof(issues));
            }

            entries.Clear();
            issues.Clear();
            if (settings == null)
            {
                issues.Add("AddressableAssetSettings is not configured.");
                return;
            }

            Dictionary<string, List<AddressableAssetEntry>> addressIndex = BuildAddressIndex(settings);
            foreach (AddressableAssetGroup group in settings.groups)
            {
                if (group == null)
                {
                    continue;
                }

                foreach (AddressableAssetEntry entry in group.entries)
                {
                    if (entry == null)
                    {
                        continue;
                    }

                    string assetPath = AssetDatabase.GUIDToAssetPath(entry.guid);
                    AudioClip clip = AssetDatabase.LoadMainAssetAtPath(assetPath) as AudioClip;
                    if (clip == null)
                    {
                        continue;
                    }

                    string address = entry.address;
                    if (string.IsNullOrWhiteSpace(address))
                    {
                        issues.Add($"AudioClip '{assetPath}' has an empty address.");
                        continue;
                    }

                    if (addressIndex[address].Count > 1)
                    {
                        issues.Add($"Audio address '{address}' has multiple direct Addressables owners, including '{assetPath}'.");
                    }

                    entries.Add(new AudioEntryInfo(address, group.Name, assetPath, clip));
                }
            }

            entries.Sort((left, right) =>
            {
                int comparison = StringComparer.OrdinalIgnoreCase.Compare(left.Address, right.Address);
                if (comparison == 0)
                {
                    comparison = StringComparer.Ordinal.Compare(left.Address, right.Address);
                }

                return comparison != 0 ? comparison : StringComparer.Ordinal.Compare(left.AssetPath, right.AssetPath);
            });
        }

        public static AudioEntryInfo[] GetEntries()
        {
            if (_cachedEntries == null)
            {
                RefreshEntryCache();
            }

            return (AudioEntryInfo[])_cachedEntries.Clone();
        }

        internal static bool TryGetCachedEntries(out AudioEntryInfo[] entries)
        {
            bool isReady = _cachedEntries != null;
            entries = _cachedEntries ?? Array.Empty<AudioEntryInfo>();
            return isReady;
        }

        internal static int GetCachedEntryMatchCount(string address)
        {
            if (string.IsNullOrEmpty(address) ||
                _cachedEntryMatchCounts == null)
            {
                return 0;
            }

            return _cachedEntryMatchCounts.TryGetValue(address, out int count)
                    ? count
                    : 0;
        }

        internal static void InvalidateEntryCache()
        {
            _cachedEntries = null;
            _cachedEntryMatchCounts = null;
            ScheduleEntryCacheRefresh();
        }

        internal static void RefreshEntryCacheForTests()
        {
            RefreshEntryCache();
        }

        private static void ScheduleEntryCacheRefresh()
        {
            if (_entryRefreshScheduled)
            {
                return;
            }

            _entryRefreshScheduled = true;
            EditorApplication.delayCall += RefreshEntryCache;
        }

        private static void RefreshEntryCache()
        {
            if (_entryRefreshScheduled)
            {
                EditorApplication.delayCall -= RefreshEntryCache;
                _entryRefreshScheduled = false;
            }

            var entries = new List<AudioEntryInfo>();
            var issues = new List<string>();
            CollectEntries(entries, issues);
            _cachedEntries = entries.ToArray();
            _cachedEntryMatchCounts = BuildMatchCounts(AddressableAssetSettingsDefaultObject.Settings, _cachedEntries);
            EntryDiscoveryCount++;
            InternalEditorUtility.RepaintAllViews();
        }

        internal static Dictionary<string, int> BuildMatchCounts(AddressableAssetSettings settings, IReadOnlyList<AudioEntryInfo> entries)
        {
            var counts = new Dictionary<string, int>(StringComparer.Ordinal);
            Dictionary<string, List<AddressableAssetEntry>> index = BuildAddressIndex(settings);
            foreach (AudioEntryInfo entry in entries)
            {
                if (entry.Clip != null && index.TryGetValue(entry.Address, out List<AddressableAssetEntry> owners))
                {
                    counts[entry.Address] = owners.Count;
                }
            }

            return counts;
        }

        private static void HandleAddressablesModification(
            AddressableAssetSettings settings,
            AddressableAssetSettings.ModificationEvent modificationEvent,
            object eventData) => InvalidateEntryCache();

        public static string BuildDefaultAddress(AudioClip clip)
        {
            return clip == null ? string.Empty : $"Audio/{clip.name}";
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

        private static Dictionary<string, List<AddressableAssetEntry>> BuildAddressIndex(AddressableAssetSettings settings)
        {
            var index = new Dictionary<string, List<AddressableAssetEntry>>(StringComparer.Ordinal);
            if (settings == null)
            {
                return index;
            }

            foreach (AddressableAssetGroup group in settings.groups)
            {
                if (group == null)
                {
                    continue;
                }

                foreach (AddressableAssetEntry entry in group.entries)
                {
                    if (entry == null || string.IsNullOrWhiteSpace(entry.address))
                    {
                        continue;
                    }

                    if (!index.TryGetValue(entry.address, out List<AddressableAssetEntry> owners))
                    {
                        owners = new List<AddressableAssetEntry>();
                        index.Add(entry.address, owners);
                    }

                    owners.Add(entry);
                }
            }

            return index;
        }

        private static void ValidateUniqueAddress(Dictionary<string, List<AddressableAssetEntry>> index, string ownerGuid, string address)
        {
            if (!index.TryGetValue(address, out List<AddressableAssetEntry> owners))
            {
                return;
            }

            foreach (AddressableAssetEntry entry in owners)
            {
                if (!string.Equals(entry.guid, ownerGuid, StringComparison.Ordinal))
                {
                    throw new InvalidOperationException($"Address '{address}' is already owned by '{AssetDatabase.GUIDToAssetPath(entry.guid)}'.");
                }
            }
        }

        private static void EnsureEditorCanMutate()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode ||
                EditorApplication.isCompiling ||
                EditorApplication.isUpdating)
            {
                throw new InvalidOperationException("Wait for the Editor to be idle and exit Play Mode " + "before changing Addressables audio entries.");
            }
        }
    }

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

    public enum ExistingAudioEntryPolicy
    {
        Keep = 0,
        MoveToSelectedGroup = 1,
        RebuildAddressAndMove = 2
    }

    public enum AudioFolderEntryAction
    {
        Keep = 0,
        Register = 1,
        Move = 2,
        RebuildAndMove = 3
    }

    public sealed class AudioFolderEntryPreview
    {
        public string Guid { get; }
        public string AssetPath { get; }
        public string Address { get; }
        public string CurrentGroupName { get; }
        public AudioFolderEntryAction Action { get; }
        public AudioClip Clip { get; }

        public AudioFolderEntryPreview(string guid, string assetPath, string address, string currentGroupName, AudioFolderEntryAction action, AudioClip clip)
        {
            Guid = guid;
            AssetPath = assetPath;
            Address = address;
            CurrentGroupName = currentGroupName;
            Action = action;
            Clip = clip;
        }
    }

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
