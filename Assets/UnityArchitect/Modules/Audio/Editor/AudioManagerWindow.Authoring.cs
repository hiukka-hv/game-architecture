using System;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.Audio.Editor
{
    public sealed partial class AudioManagerWindow : EditorWindow
    {
        private bool DrawDestination()
        {
            AddressableAssetSettings settings =
                AddressableAssetSettingsDefaultObject.Settings;
            if (settings == null)
            {
                EditorGUILayout.HelpBox("AddressableAssetSettings is not configured.", MessageType.Error);

                using (new EditorGUI.DisabledScope(IsEditorBusy()))
                {
                    if (EditorUiLayout.PrimaryButton("Create Addressables Settings"))
                    {
                        Execute(() => AudioAddressableEditorUtility .CreateDefaultSettings());
                    }
                }

                return false;
            }

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            using (new EditorGUI.DisabledScope(IsEditorBusy()))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorUiLayout.DrawSectionHeader("Destination");

                    if (EditorUiLayout.CompactButton("Groups", 70f, "Open Addressables Groups."))
                    {
                        EditorApplication.ExecuteMenuItem("Window/Asset Management/Addressables/Groups");
                    }
                }
                EditorGUILayout.HelpBox(
                    "New clips and folder entries are written to this " +
                    "Addressables group. Existing folder entries move here " +
                    "only when the selected policy says to move them.",
                    MessageType.Info);

                if (_groups.Length == 0)
                {
                    EditorGUILayout.HelpBox("No writable Addressables groups are available.", MessageType.Error);
                }
                else
                {
                    EditorGUI.BeginChangeCheck();
                    int nextGroupIndex = EditorGUILayout.Popup("Destination Group", Mathf.Clamp(_groupIndex, 0, _groups.Length - 1), _groupNames);
                    if (EditorGUI.EndChangeCheck())
                    {
                        SelectDestinationGroup(nextGroupIndex);
                    }
                }

            }

            return true;
        }

        private void DrawAuthoring()
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            using (new EditorGUI.DisabledScope(IsEditorBusy()))
            {
                EditorUiLayout.DrawSectionHeader("Register Audio Clip");

                EditorGUI.BeginChangeCheck();
                AudioClip nextClip = (AudioClip)EditorGUILayout.ObjectField("Audio Clip", _clip, typeof(AudioClip), false);
                if (EditorGUI.EndChangeCheck())
                {
                    SelectClip(nextClip);
                }

                _address = EditorGUILayout.TextField("Address", _address ?? string.Empty);

                using (new EditorGUILayout.HorizontalScope())
                {
                    if (EditorUiLayout.CompactButton("Apply Name", EditorUiMetrics.StandardActionWidth, "Apply the default Addressables name."))
                    {
                        _address =
                            AudioAddressableEditorUtility
                                .BuildDefaultAddress(_clip);
                    }

                    using (new EditorGUI.DisabledScope(_clip == null || _groups.Length == 0))
                    {
                        if (EditorUiLayout.CompactButton("Register", EditorUiMetrics.StandardActionWidth, "Register the clip or update its existing entry."))
                        {
                            RegisterSelectedClip();
                        }
                    }
                }
            }
        }

        private void DrawFolderAuthoring()
        {
            AddressableAssetSettings settings =
                AddressableAssetSettingsDefaultObject.Settings;
            if (settings == null)
            {
                return;
            }

            EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            using (new EditorGUI.DisabledScope(IsEditorBusy()))
            {
                EditorUiLayout.DrawSectionHeader("Register Audio Folder");
                EditorGUILayout.HelpBox(
                    "Scan AudioClip assets recursively. Existing entries " +
                    "are kept by default so serialized audio addresses " +
                    "remain valid.",
                    MessageType.Info);

                EditorGUI.BeginChangeCheck();
                DefaultAsset nextFolder =
                    (DefaultAsset)EditorGUILayout.ObjectField("Audio Folder", _folder, typeof(DefaultAsset), false);
                string nextPrefix = EditorGUILayout.TextField("Address Prefix", _folderPrefix ?? string.Empty);
                ExistingAudioEntryPolicy nextPolicy =
                    (ExistingAudioEntryPolicy)EditorGUILayout.EnumPopup("Existing Entries", _existingPolicy);
                if (EditorGUI.EndChangeCheck())
                {
                    _folder = nextFolder;
                    _folderPrefix = nextPrefix;
                    _existingPolicy = nextPolicy;
                    RefreshFolderPreview();
                }

                EditorGUILayout.HelpBox(GetExistingPolicyDescription(), MessageType.None);

                DrawFolderPreview();

                bool hasChanges = _folderPreview != null &&
                                  _folderPreview.RegisterCount +
                                  _folderPreview.MoveCount +
                                  _folderPreview.RebuildCount > 0;
                bool hasIssues = _folderPreview == null ||
                                 _folderPreview.Issues.Count > 0;

                using (new EditorGUI.DisabledScope(_groups.Length == 0 || !hasChanges || hasIssues))
                {
                    if (EditorUiLayout.PrimaryButton("Register Folder"))
                    {
                        RegisterSelectedFolder();
                    }
                }
            }
        }

        private void DrawFolderPreview()
        {
            if (_folder == null)
            {
                EditorGUILayout.HelpBox("Select a project folder to preview its AudioClips.", MessageType.None);
                return;
            }

            if (_folderPreview == null)
            {
                return;
            }

            EditorGUILayout.HelpBox(
                $"Destination '{GetSelectedGroupName()}'. " +
                $"{_folderPreview.Entries.Count} clip(s): " +
                $"{_folderPreview.RegisterCount} register, " +
                $"{_folderPreview.MoveCount} move, " +
                $"{_folderPreview.RebuildCount} rebuild, " +
                $"{_folderPreview.KeepCount} keep.",
                _folderPreview.Issues.Count == 0
                    ? MessageType.None
                    : MessageType.Error);

            for (int index = 0;
                 index < _folderPreview.Issues.Count;
                 index++)
            {
                EditorGUILayout.HelpBox(_folderPreview.Issues[index], MessageType.Error);
            }
        }

        private void RegisterSelectedClip()
        {
            Execute(
                () =>
                {
                    AudioEntryInfo result = AudioAddressableEditorUtility.Register(_clip, GetSelectedGroup(), _address);
                    SelectClip(result.Clip);
                });
        }

        private void RegisterSelectedFolder()
        {
            Execute(
                () =>
                {
                    AudioFolderRegistrationResult result =
                        AudioAddressableEditorUtility.RegisterFolder(_folder, GetSelectedGroup(), _folderPrefix, _existingPolicy);

                    Debug.Log(
                        "Audio folder registration completed: " +
                        $"{result.Registered} registered, " +
                        $"{result.Moved} moved, " +
                        $"{result.Rebuilt} rebuilt, " +
                        $"{result.Skipped} kept.");
                });
        }

        private void SelectClip(AudioClip clip)
        {
            _clip = clip;
            if (_clip == null)
            {
                _address = string.Empty;
                return;
            }

            AddressableAssetSettings settings =
                AddressableAssetSettingsDefaultObject.Settings;
            string guid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(_clip));
            AddressableAssetEntry entry = settings?.FindAssetEntry(guid);

            if (entry == null)
            {
                _address =
                    AudioAddressableEditorUtility.BuildDefaultAddress(_clip);
                return;
            }

            _address = entry.address;
            for (int index = 0; index < _groups.Length; index++)
            {
                if (_groups[index] == entry.parentGroup)
                {
                    SelectDestinationGroup(index);
                    break;
                }
            }
        }

        private string GetExistingPolicyDescription()
        {
            switch (_existingPolicy)
            {
                case ExistingAudioEntryPolicy.Keep:
                    return "Keep: existing entries retain their current " +
                           "group and address.";
                case ExistingAudioEntryPolicy.MoveToSelectedGroup:
                    return "Move To Selected Group: existing entries move " +
                           $"to '{GetSelectedGroupName()}' and retain their " +
                           "current address.";
                case ExistingAudioEntryPolicy.RebuildAddressAndMove:
                    return "Rebuild Address And Move: existing entries move " +
                           $"to '{GetSelectedGroupName()}' and receive an " +
                           "address generated from the folder prefix and " +
                           "relative path.";
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }
    }
}
