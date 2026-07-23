using System;
using System.Collections.Generic;
using Game.Persistent;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEngine;

namespace Game.Editor
{
    public sealed class AudioManagerWindow : EditorWindow
    {
        private readonly List<AudioEntryInfo> _entries =
            new List<AudioEntryInfo>();
        private readonly List<string> _issues =
            new List<string>();

        private Vector2 _scroll;
        private string _search = string.Empty;

        [MenuItem("Tools/Unity Architect/Audio/Audio Manager")]
        public static void Open()
        {
            AudioManagerWindow window =
                GetWindow<AudioManagerWindow>();
            window.titleContent = new GUIContent("Audio Manager");
            window.minSize = new Vector2(680f, 420f);
            window.Show();
        }

        private void OnEnable()
        {
            titleContent = new GUIContent("Audio Manager");
            minSize = new Vector2(680f, 420f);
            EditorApplication.projectChanged += Refresh;
            Refresh();
        }

        private void OnDisable()
        {
            EditorApplication.projectChanged -= Refresh;
        }

        private void OnGUI()
        {
            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField(
                "Addressable Audio",
                EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Review AudioClip addresses used by IAudioService. Runtime " +
                "loads clips by address and releases them after playback.",
                MessageType.Info);

            DrawToolbar();
            DrawValidation();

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

        private void DrawToolbar()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                _search = EditorGUILayout.TextField(
                    _search ?? string.Empty,
                    EditorStyles.toolbarSearchField,
                    GUILayout.Height(24f));

                if (GUILayout.Button(
                        "Clear",
                        EditorStyles.toolbarButton,
                        GUILayout.Width(52f),
                        GUILayout.Height(24f)))
                {
                    _search = string.Empty;
                    GUI.FocusControl(null);
                }

                if (GUILayout.Button(
                        "Refresh",
                        EditorStyles.toolbarButton,
                        GUILayout.Width(64f),
                        GUILayout.Height(24f)))
                {
                    Refresh();
                }

                if (GUILayout.Button(
                        "Groups",
                        EditorStyles.toolbarButton,
                        GUILayout.Width(60f),
                        GUILayout.Height(24f)))
                {
                    EditorApplication.ExecuteMenuItem(
                        "Window/Asset Management/Addressables/Groups");
                }
            }

            EditorGUILayout.Space(5f);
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

        private static void DrawEntry(
            AudioEntryInfo entry)
        {
            using (new EditorGUILayout.VerticalScope(
                       EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField(
                    entry.Address,
                    EditorStyles.boldLabel);
                EditorGUILayout.LabelField(
                    "Group",
                    entry.GroupName);
                EditorGUILayout.LabelField(
                    "Asset",
                    entry.AssetPath);
                EditorGUILayout.LabelField(
                    "Clip",
                    $"{entry.Clip.length:0.###}s · " +
                    $"{entry.Clip.channels} channel(s) · " +
                    $"{entry.Clip.frequency} Hz");

                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button(
                            "Select",
                            GUILayout.Height(25f)))
                    {
                        Selection.activeObject = entry.Clip;
                        EditorGUIUtility.PingObject(entry.Clip);
                    }

                    if (GUILayout.Button(
                            "Copy Address",
                            GUILayout.Height(25f)))
                    {
                        EditorGUIUtility.systemCopyBuffer =
                            entry.Address;
                    }
                }
            }
        }

        private bool MatchesSearch(
            AudioEntryInfo entry)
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
            AudioEditorUtility.CollectEntries(
                _entries,
                _issues);
            Repaint();
        }
    }

    internal static class AudioEditorUtility
    {
        public static void CollectEntries(
            List<AudioEntryInfo> entries,
            List<string> issues)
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

            AddressableAssetSettings settings =
                AddressableAssetSettingsDefaultObject.Settings;
            if (settings == null)
            {
                issues.Add(
                    "AddressableAssetSettings is not configured.");
                return;
            }

            Dictionary<string, string> addresses =
                new Dictionary<string, string>(
                    StringComparer.Ordinal);

            IReadOnlyList<AddressableAssetGroup> groups =
                settings.groups;
            for (int groupIndex = 0;
                 groupIndex < groups.Count;
                 groupIndex++)
            {
                AddressableAssetGroup group = groups[groupIndex];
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

                    string assetPath =
                        AssetDatabase.GUIDToAssetPath(entry.guid);
                    AudioClip clip =
                        AssetDatabase.LoadAssetAtPath<AudioClip>(
                            assetPath);
                    if (clip == null)
                    {
                        continue;
                    }

                    string address =
                        entry.address?.Trim();
                    if (string.IsNullOrEmpty(address))
                    {
                        issues.Add(
                            $"AudioClip '{assetPath}' has an empty address.");
                        continue;
                    }

                    if (addresses.TryGetValue(
                            address,
                            out string previousPath))
                    {
                        issues.Add(
                            $"Audio address '{address}' is duplicated by " +
                            $"'{previousPath}' and '{assetPath}'.");
                    }
                    else
                    {
                        addresses.Add(
                            address,
                            assetPath);
                    }

                    entries.Add(
                        new AudioEntryInfo(
                            address,
                            group.Name,
                            assetPath,
                            clip));
                }
            }

            entries.Sort(
                (left, right) =>
                    string.Compare(
                        left.Address,
                        right.Address,
                        StringComparison.OrdinalIgnoreCase));
        }
    }

    internal sealed class AudioEntryInfo
    {
        public string Address { get; }
        public string GroupName { get; }
        public string AssetPath { get; }
        public AudioClip Clip { get; }

        public AudioEntryInfo(
            string address,
            string groupName,
            string assetPath,
            AudioClip clip)
        {
            Address = address;
            GroupName = groupName;
            AssetPath = assetPath;
            Clip = clip;
        }
    }

    [CustomEditor(typeof(AudioServiceInstaller))]
    internal sealed class AudioServiceInstallerEditor :
        UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            EditorGUILayout.Space(8f);

            if (GUILayout.Button(
                    "Open Audio Manager",
                    GUILayout.Height(28f)))
            {
                AudioManagerWindow.Open();
            }
        }
    }
}
