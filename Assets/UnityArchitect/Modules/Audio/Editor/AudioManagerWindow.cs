using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.Audio.Editor
{
    public sealed class AudioManagerWindow : EditorWindow
    {
        private readonly List<AudioEntryInfo> _entries =
            new List<AudioEntryInfo>();
        private readonly List<string> _issues =
            new List<string>();

        private AudioClip _clip;
        private AddressableAssetGroup[] _groups =
            Array.Empty<AddressableAssetGroup>();
        private string[] _groupNames = Array.Empty<string>();
        private int _groupIndex;
        private string _selectedGroupGuid = string.Empty;
        private string _address = string.Empty;
        private DefaultAsset _folder;
        private string _folderPrefix = "Audio";
        private ExistingAudioEntryPolicy _existingPolicy =
            ExistingAudioEntryPolicy.Keep;
        private AudioFolderPreview _folderPreview;
        private string _search = string.Empty;
        private Vector2 _scroll;
        private bool _refreshScheduled;

        [MenuItem("Tools/Unity Architect/Audio/Audio Manager")]
        public static void Open()
        {
            AudioManagerWindow window = GetWindow<AudioManagerWindow>();
            window.titleContent = new GUIContent("Audio Manager");
            window.minSize = EditorUiMetrics.DefaultManagerMinSize;
            window.Show();
        }

        private void OnEnable()
        {
            titleContent = new GUIContent("Audio Manager");
            minSize = EditorUiMetrics.DefaultManagerMinSize;
            EditorApplication.projectChanged += ScheduleRefresh;
            Refresh();
        }

        private void OnDisable()
        {
            EditorApplication.projectChanged -= ScheduleRefresh;
            EditorApplication.delayCall -= RunScheduledRefresh;
            _refreshScheduled = false;
        }

        private void ScheduleRefresh()
        {
            if (_refreshScheduled)
            {
                return;
            }

            _refreshScheduled = true;
            EditorApplication.delayCall += RunScheduledRefresh;
        }

        private void RunScheduledRefresh()
        {
            EditorApplication.delayCall -= RunScheduledRefresh;
            _refreshScheduled = false;

            if (this != null)
            {
                Refresh();
            }
        }

        private void OnGUI()
        {
            EditorGUILayout.Space(EditorUiMetrics.OuterPadding);
            EditorUiLayout.DrawPageHeader(
                "Audio Manager",
                "Register AudioClip assets with stable addresses used by " +
                "IAudioService. Re-registering the same clip updates it " +
                "without creating a duplicate entry.");

            if (!DrawDestination())
            {
                return;
            }

            DrawAuthoring();
            DrawFolderAuthoring();
            EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
            EditorUiLayout.DrawSectionHeader("Registered Audio");
            DrawToolbar();
            DrawValidation();
            DrawEntries();
        }

        private bool DrawDestination()
        {
            AddressableAssetSettings settings =
                AddressableAssetSettingsDefaultObject.Settings;
            if (settings == null)
            {
                EditorGUILayout.HelpBox(
                    "AddressableAssetSettings is not configured.",
                    MessageType.Error);

                using (new EditorGUI.DisabledScope(IsEditorBusy()))
                {
                    if (EditorUiLayout.PrimaryButton(
                            "Create Addressables Settings"))
                    {
                        Execute(
                            () =>
                                AudioAddressableEditorUtility
                                    .CreateDefaultSettings());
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

                    if (EditorUiLayout.CompactButton(
                            "Groups",
                            70f,
                            "Open Addressables Groups."))
                    {
                        EditorApplication.ExecuteMenuItem(
                            "Window/Asset Management/Addressables/Groups");
                    }
                }
                EditorGUILayout.HelpBox(
                    "New clips and folder entries are written to this " +
                    "Addressables group. Existing folder entries move here " +
                    "only when the selected policy says to move them.",
                    MessageType.Info);

                if (_groups.Length == 0)
                {
                    EditorGUILayout.HelpBox(
                        "No writable Addressables groups are available.",
                        MessageType.Error);
                }
                else
                {
                    EditorGUI.BeginChangeCheck();
                    int nextGroupIndex = EditorGUILayout.Popup(
                        "Destination Group",
                        Mathf.Clamp(_groupIndex, 0, _groups.Length - 1),
                        _groupNames);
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
                AudioClip nextClip = (AudioClip)EditorGUILayout.ObjectField(
                    "Audio Clip",
                    _clip,
                    typeof(AudioClip),
                    false);
                if (EditorGUI.EndChangeCheck())
                {
                    SelectClip(nextClip);
                }

                _address = EditorGUILayout.TextField(
                    "Address",
                    _address ?? string.Empty);

                using (new EditorGUILayout.HorizontalScope())
                {
                    if (EditorUiLayout.CompactButton(
                            "Apply Name",
                            EditorUiMetrics.StandardActionWidth,
                            "Apply the default Addressables name."))
                    {
                        _address =
                            AudioAddressableEditorUtility
                                .BuildDefaultAddress(_clip);
                    }

                    using (new EditorGUI.DisabledScope(
                               _clip == null || _groups.Length == 0))
                    {
                        if (EditorUiLayout.CompactButton(
                                "Register",
                                EditorUiMetrics.StandardActionWidth,
                                "Register the clip or update its existing entry."))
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
                    (DefaultAsset)EditorGUILayout.ObjectField(
                        "Audio Folder",
                        _folder,
                        typeof(DefaultAsset),
                        false);
                string nextPrefix = EditorGUILayout.TextField(
                    "Address Prefix",
                    _folderPrefix ?? string.Empty);
                ExistingAudioEntryPolicy nextPolicy =
                    (ExistingAudioEntryPolicy)EditorGUILayout.EnumPopup(
                        "Existing Entries",
                        _existingPolicy);
                if (EditorGUI.EndChangeCheck())
                {
                    _folder = nextFolder;
                    _folderPrefix = nextPrefix;
                    _existingPolicy = nextPolicy;
                    RefreshFolderPreview();
                }

                EditorGUILayout.HelpBox(
                    GetExistingPolicyDescription(),
                    MessageType.None);

                DrawFolderPreview();

                bool hasChanges = _folderPreview != null &&
                                  _folderPreview.RegisterCount +
                                  _folderPreview.MoveCount +
                                  _folderPreview.RebuildCount > 0;
                bool hasIssues = _folderPreview == null ||
                                 _folderPreview.Issues.Count > 0;

                using (new EditorGUI.DisabledScope(
                           _groups.Length == 0 ||
                           !hasChanges ||
                           hasIssues))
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
                EditorGUILayout.HelpBox(
                    "Select a project folder to preview its AudioClips.",
                    MessageType.None);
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
                EditorGUILayout.HelpBox(
                    _folderPreview.Issues[index],
                    MessageType.Error);
            }
        }

        private void DrawToolbar()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                _search = EditorGUILayout.TextField(
                    _search ?? string.Empty,
                    EditorStyles.toolbarSearchField,
                    GUILayout.Height(EditorUiMetrics.ToolbarHeight));

                if (EditorUiLayout.ToolbarButton(
                        "Clear",
                        EditorUiMetrics.CompactActionWidth,
                        "Clear the audio search."))
                {
                    _search = string.Empty;
                    GUI.FocusControl(null);
                }

                if (EditorUiLayout.ToolbarButton(
                        "Refresh",
                        EditorUiMetrics.CompactActionWidth,
                        "Refresh registered audio entries."))
                {
                    Refresh();
                }

            }
        }

        private void DrawValidation()
        {
            if (_issues.Count == 0)
            {
                EditorGUILayout.HelpBox(
                    $"{_entries.Count} direct AudioClip address(es) valid.",
                    MessageType.None);
                return;
            }

            for (int index = 0; index < _issues.Count; index++)
            {
                EditorGUILayout.HelpBox(
                    _issues[index],
                    MessageType.Error);
            }
        }

        private void DrawEntries()
        {
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            int visibleCount = 0;

            for (int index = 0; index < _entries.Count; index++)
            {
                AudioEntryInfo entry = _entries[index];
                if (!MatchesSearch(entry))
                {
                    continue;
                }

                DrawEntry(entry);
                visibleCount++;
            }

            if (visibleCount == 0)
            {
                EditorGUILayout.HelpBox(
                    _entries.Count == 0
                        ? "No direct Addressable AudioClip entries were found."
                        : "No audio entry matches the current search.",
                    MessageType.None);
            }

            EditorGUILayout.EndScrollView();
        }

        private void DrawEntry(AudioEntryInfo entry)
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField(
                    entry.Address,
                    EditorStyles.boldLabel);
                EditorGUILayout.LabelField("Group", entry.GroupName);
                EditorGUILayout.LabelField("Asset", entry.AssetPath);
                EditorGUILayout.LabelField(
                    "Clip",
                    $"{entry.Clip.length:0.###}s · " +
                    $"{entry.Clip.channels} channel(s) · " +
                    $"{entry.Clip.frequency} Hz");

                using (new EditorGUILayout.HorizontalScope())
                {
                    if (EditorUiLayout.CompactButton(
                            "Edit",
                            EditorUiMetrics.CompactActionWidth,
                            "Load this clip into the registration form."))
                    {
                        SelectClip(entry.Clip);
                    }

                    if (EditorUiLayout.CompactButton(
                            "Select",
                            EditorUiMetrics.CompactActionWidth,
                            "Select and ping this AudioClip."))
                    {
                        Selection.activeObject = entry.Clip;
                        EditorGUIUtility.PingObject(entry.Clip);
                    }

                    if (EditorUiLayout.CompactButton(
                            "Copy",
                            EditorUiMetrics.CompactActionWidth,
                            "Copy this Addressables address."))
                    {
                        EditorGUIUtility.systemCopyBuffer = entry.Address;
                    }
                }
            }
        }

        private void RegisterSelectedClip()
        {
            Execute(
                () =>
                {
                        AudioEntryInfo result =
                            AudioAddressableEditorUtility.Register(
                                _clip,
                                GetSelectedGroup(),
                                _address);
                    SelectClip(result.Clip);
                });
        }

        private void RegisterSelectedFolder()
        {
            Execute(
                () =>
                {
                    AudioFolderRegistrationResult result =
                        AudioAddressableEditorUtility.RegisterFolder(
                            _folder,
                            GetSelectedGroup(),
                            _folderPrefix,
                            _existingPolicy);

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
            string guid = AssetDatabase.AssetPathToGUID(
                AssetDatabase.GetAssetPath(_clip));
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

        private bool MatchesSearch(AudioEntryInfo entry)
        {
            if (string.IsNullOrWhiteSpace(_search))
            {
                return true;
            }

            string value = _search.Trim();
            return entry.Address.IndexOf(
                       value,
                       StringComparison.OrdinalIgnoreCase) >= 0 ||
                   entry.GroupName.IndexOf(
                       value,
                       StringComparison.OrdinalIgnoreCase) >= 0 ||
                   entry.AssetPath.IndexOf(
                       value,
                       StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private void Refresh()
        {
            EditorApplication.delayCall -= RunScheduledRefresh;
            _refreshScheduled = false;
            RefreshGroups();
            AudioAddressableEditorUtility.CollectEntries(
                _entries,
                _issues);
            RefreshFolderPreview();
            Repaint();
        }

        private void RefreshFolderPreview()
        {
            if (_folder == null || _groups.Length == 0)
            {
                _folderPreview = null;
                return;
            }

            _folderPreview =
                AudioAddressableEditorUtility.PreviewFolder(
                    _folder,
                    GetSelectedGroup(),
                    _folderPrefix,
                    _existingPolicy);
        }

        private void RefreshGroups()
        {
            AddressableAssetSettings settings =
                AddressableAssetSettingsDefaultObject.Settings;
            string previousGuid = GetSelectedGroup()?.Guid ??
                                  _selectedGroupGuid;
            var groups = new List<AddressableAssetGroup>();

            if (settings != null)
            {
                foreach (AddressableAssetGroup group in settings.groups)
                {
                    if (group != null && !group.ReadOnly)
                    {
                        groups.Add(group);
                    }
                }
            }

            _groups = groups.ToArray();
            _groupNames = new string[_groups.Length];
            for (int index = 0; index < _groups.Length; index++)
            {
                _groupNames[index] = _groups[index].Name;
            }

            int selectedIndex = FindGroupIndex(previousGuid);
            if (selectedIndex < 0 && settings?.DefaultGroup != null)
            {
                selectedIndex = FindGroupIndex(settings.DefaultGroup.Guid);
            }

            _groupIndex = _groups.Length == 0
                ? 0
                : selectedIndex >= 0
                    ? selectedIndex
                    : 0;
            _selectedGroupGuid = GetSelectedGroup()?.Guid ?? string.Empty;
        }

        private AddressableAssetGroup GetSelectedGroup()
        {
            return _groups.Length == 0
                ? null
                : _groups[Mathf.Clamp(
                    _groupIndex,
                    0,
                    _groups.Length - 1)];
        }

        private string GetSelectedGroupName()
        {
            return GetSelectedGroup()?.Name ?? "None";
        }

        private int FindGroupIndex(string guid)
        {
            if (string.IsNullOrEmpty(guid))
            {
                return -1;
            }

            for (int index = 0; index < _groups.Length; index++)
            {
                if (string.Equals(
                        _groups[index].Guid,
                        guid,
                        StringComparison.Ordinal))
                {
                    return index;
                }
            }

            return -1;
        }

        private void SelectDestinationGroup(int index)
        {
            if (_groups.Length == 0)
            {
                _groupIndex = 0;
                _selectedGroupGuid = string.Empty;
                RefreshFolderPreview();
                return;
            }

            _groupIndex = Mathf.Clamp(index, 0, _groups.Length - 1);
            _selectedGroupGuid = _groups[_groupIndex].Guid;
            RefreshFolderPreview();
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

        private void Execute(Action action)
        {
            try
            {
                action();
                Refresh();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                EditorUtility.DisplayDialog(
                    "Audio Manager",
                    exception.Message,
                    "OK");
            }
        }

        private static bool IsEditorBusy()
        {
            return EditorApplication.isPlayingOrWillChangePlaymode ||
                   EditorApplication.isCompiling ||
                   EditorApplication.isUpdating;
        }
    }

    [CustomEditor(typeof(UnityAudioHost))]
    public sealed class UnityAudioHostEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);

            if (EditorUiLayout.PrimaryButton("Open Audio Manager"))
            {
                AudioManagerWindow.Open();
            }
        }
    }
}
