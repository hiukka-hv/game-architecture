using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.Audio.Editor
{
    /// <summary>Editor window for browsing, registering and validating Addressables audio entries.</summary>
    public sealed partial class AudioManagerWindow : EditorWindow
    {
        private readonly List<AudioEntryInfo> _entries = new List<AudioEntryInfo>();
        private readonly List<string> _issues = new List<string>();

        private AudioClip _clip;
        private AddressableAssetGroup[] _groups = Array.Empty<AddressableAssetGroup>();
        private string[] _groupNames = Array.Empty<string>();
        private int _groupIndex;
        private string _selectedGroupGuid = string.Empty;
        private string _address = string.Empty;
        private DefaultAsset _folder;
        private string _folderPrefix = "Audio";
        private ExistingAudioEntryPolicy _existingPolicy = ExistingAudioEntryPolicy.Keep;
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
            Undo.undoRedoPerformed += ScheduleRefresh;
            AddressableAssetSettings.OnModificationGlobal += OnAddressablesModified;
            Refresh();
        }

        private void OnDisable()
        {
            EditorApplication.projectChanged -= ScheduleRefresh;
            Undo.undoRedoPerformed -= ScheduleRefresh;
            AddressableAssetSettings.OnModificationGlobal -= OnAddressablesModified;
            EditorApplication.delayCall -= RunScheduledRefresh;
            _refreshScheduled = false;
        }

        private void OnAddressablesModified(
            AddressableAssetSettings settings,
            AddressableAssetSettings.ModificationEvent modificationEvent,
            object eventData)
        {
            ScheduleRefresh();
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
            using (EditorUiPage.Page())
            {
                DrawWindow();
            }
        }

        private void DrawWindow()
        {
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

            using (EditorUiPage.Card("Registered Audio"))
            {
                DrawToolbar();
                DrawValidation();
                DrawEntries();
            }
        }

        private void Refresh()
        {
            EditorApplication.delayCall -= RunScheduledRefresh;
            _refreshScheduled = false;
            RefreshGroups();
            AudioAddressableEditorUtility.CollectEntries(_entries, _issues);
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
                AudioAddressableEditorUtility.PreviewFolder(_folder, GetSelectedGroup(), _folderPrefix, _existingPolicy);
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
                ScheduleRefresh();
                Debug.LogException(exception);
                EditorUtility.DisplayDialog("Audio Manager", exception.Message, "OK");
            }
        }

        private static bool IsEditorBusy()
        {
            return EditorUiProperty.IsAuthoringBusy();
        }
    }
}
