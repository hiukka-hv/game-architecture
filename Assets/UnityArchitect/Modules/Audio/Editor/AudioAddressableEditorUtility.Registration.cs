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
    public static partial class AudioAddressableEditorUtility
    {
        public static AudioEntryInfo Register(AudioClip clip, AddressableAssetGroup group, string address)
        {
            return Register(AddressableAssetSettingsDefaultObject.Settings, clip, group, address);
        }

        internal static AudioEntryInfo Register(
            AddressableAssetSettings settings,
            AudioClip clip,
            AddressableAssetGroup group,
            string address)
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
            AddressableAssetEntry entry = EnsureRegistered(settings, group, guid, validAddress, assetPath);
            return new AudioEntryInfo(entry.address, entry.parentGroup?.Name ?? string.Empty, assetPath, asset);
        }

        private static AddressableAssetEntry EnsureRegistered(AddressableAssetSettings settings,
            AddressableAssetGroup group, string guid, string validAddress, string assetPath)
        {
            AddressableAssetEntry existing = settings.FindAssetEntry(guid);
            bool unchanged = existing != null && existing.parentGroup == group &&
                string.Equals(existing.address, validAddress, StringComparison.Ordinal);
            if (unchanged)
            {
                return existing;
            }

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
            return existing;
        }

        public static AudioFolderRegistrationResult RegisterFolder(
            DefaultAsset folder,
            AddressableAssetGroup group,
            string addressPrefix,
            ExistingAudioEntryPolicy existingPolicy)
        {
            return RegisterFolder(
                AddressableAssetSettingsDefaultObject.Settings,
                folder,
                group,
                addressPrefix,
                existingPolicy);
        }

        internal static AudioFolderRegistrationResult RegisterFolder(
            AddressableAssetSettings settings,
            DefaultAsset folder,
            AddressableAssetGroup group,
            string addressPrefix,
            ExistingAudioEntryPolicy existingPolicy)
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

        internal static void ExecuteRegistration(
            AddressableAssetSettings settings,
            IEnumerable<AddressableAssetGroup> groups,
            string undoName,
            Action mutation)
        {
            RegistrationState before = RegistrationState.Capture(settings, groups);
            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(undoName);
            Undo.RegisterCompleteObjectUndo(settings, undoName);
            foreach (AddressableAssetGroup group in groups)
            {
                Undo.RegisterCompleteObjectUndo(group, undoName);
            }

            bool saving = false;
            try
            {
                mutation();
                saving = true;
                SaveRegistrationAssets(settings, groups);
                Undo.CollapseUndoOperations(undoGroup);
            }
            catch (Exception mutationFailure)
            {
                try
                {
                    Undo.RevertAllDownToGroup(undoGroup);
                    before.Restore();
                    if (saving)
                    {
                        SaveRegistrationAssets(settings, groups);
                    }
                    else
                    {
                        // Nothing reached disk. Saving the reverted objects now has dropped moved entries from their
                        // source group, so only the dirty flags go back to what they were.
                        before.RestoreDirtiness();
                    }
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

        // Serialized contents and dirty flags of the assets one registration may touch.
        private sealed class RegistrationState
        {
            private readonly List<(UnityEngine.Object Asset, string Json, bool WasDirty)> _assets =
                new List<(UnityEngine.Object, string, bool)>();

            public static RegistrationState Capture(AddressableAssetSettings settings, IEnumerable<AddressableAssetGroup> groups)
            {
                RegistrationState state = new RegistrationState();
                state.Add(settings);
                foreach (AddressableAssetGroup group in groups)
                {
                    state.Add(group);
                }

                return state;
            }

            public void Restore()
            {
                foreach (var entry in _assets)
                {
                    EditorJsonUtility.FromJsonOverwrite(entry.Json, entry.Asset);
                }
            }

            public void RestoreDirtiness()
            {
                foreach (var entry in _assets)
                {
                    if (entry.WasDirty)
                    {
                        EditorUtility.SetDirty(entry.Asset);
                    }
                    else
                    {
                        EditorUtility.ClearDirty(entry.Asset);
                    }
                }
            }

            private void Add(UnityEngine.Object asset)
            {
                _assets.Add((asset, EditorJsonUtility.ToJson(asset), EditorUtility.IsDirty(asset)));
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
    }
}
