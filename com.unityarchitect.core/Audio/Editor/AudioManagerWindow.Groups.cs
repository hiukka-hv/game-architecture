using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.Audio.Editor
{
    public sealed partial class AudioManagerWindow : EditorWindow
    {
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
                : _groups[Mathf.Clamp(_groupIndex, 0, _groups.Length - 1)];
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
                if (string.Equals(_groups[index].Guid, guid, StringComparison.Ordinal))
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
    }
}
