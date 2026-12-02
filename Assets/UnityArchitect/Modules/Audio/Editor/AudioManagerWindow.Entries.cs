using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.Audio.Editor
{
    public sealed partial class AudioManagerWindow : EditorWindow
    {
        private void DrawToolbar()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                _search = EditorGUILayout.TextField(_search ?? string.Empty, EditorStyles.toolbarSearchField, GUILayout.Height(EditorUiMetrics.ToolbarHeight));

                if (EditorUiLayout.ToolbarButton("Clear", EditorUiMetrics.CompactActionWidth, "Clear the audio search."))
                {
                    _search = string.Empty;
                    GUI.FocusControl(null);
                }

                if (EditorUiLayout.ToolbarButton("Refresh", EditorUiMetrics.CompactActionWidth, "Refresh registered audio entries."))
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
                EditorGUILayout.HelpBox(_issues[index], MessageType.Error);
            }
        }

        private void DrawEntries()
        {
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            int visibleCount = 0;

            for (int index = 0; index < _entries.Count; index++)
            {
                AudioEntryInfo entry = _entries[index];
                if (entry.Clip == null)
                {
                    ScheduleRefresh();
                    continue;
                }

                if (!AudioAddressPicker.MatchesSearch(entry, _search))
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
                EditorGUILayout.LabelField(entry.Address, EditorStyles.boldLabel);
                EditorGUILayout.LabelField("Group", entry.GroupName);
                EditorGUILayout.LabelField("Asset", entry.AssetPath);
                EditorGUILayout.LabelField(
                    "Clip",
                    $"{entry.Clip.length:0.###}s · " +
                    $"{entry.Clip.channels} channel(s) · " +
                    $"{entry.Clip.frequency} Hz");

                using (new EditorGUILayout.HorizontalScope())
                {
                    if (EditorUiLayout.CompactButton("Edit", EditorUiMetrics.CompactActionWidth, "Load this clip into the registration form."))
                    {
                        SelectClip(entry.Clip);
                    }

                    if (EditorUiLayout.CompactButton("Select", EditorUiMetrics.CompactActionWidth, "Select and ping this AudioClip."))
                    {
                        Selection.activeObject = entry.Clip;
                        EditorGUIUtility.PingObject(entry.Clip);
                    }

                    if (EditorUiLayout.CompactButton("Copy", EditorUiMetrics.CompactActionWidth, "Copy this Addressables address."))
                    {
                        EditorGUIUtility.systemCopyBuffer = entry.Address;
                    }
                }
            }
        }
    }
}
