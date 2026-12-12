using UnityEditor;
using UnityEngine;

namespace Game.Gameplay.Editor
{
    /// <summary>
    /// Shows the authoring issues of a mode from its last check, with a Refresh button and a warning while that check
    /// is out of date, so drawing never re-checks every level prefab. Stateless; editor main thread only.
    /// </summary>
    internal static class LevelModeIssuesView
    {
        public static void Draw(LevelModeDefinition mode)
        {
            LevelCheckCache.ModeCheck check = LevelCheckCache.Mode(mode);
            bool stale = LevelCheckCache.IsStale(check, mode);
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField("Issues", EditorStyles.boldLabel);
                if (GUILayout.Button("Refresh", GUILayout.Width(80f)))
                {
                    check = LevelCheckCache.RefreshMode(mode);
                    stale = false;
                }
            }

            if (stale)
            {
                EditorGUILayout.HelpBox(check == null ? "Press Refresh to check this mode and its levels."
                    : "The mode, its catalog or Addressables changed since the last check. Press Refresh.",
                    MessageType.Warning);
            }

            if (check == null)
            {
                return;
            }

            if (check.Issues.Count == 0)
            {
                EditorGUILayout.HelpBox("No issues.", MessageType.Info);
            }
            else
            {
                EditorGUILayout.HelpBox(string.Join("\n", check.Issues), MessageType.Error);
            }
        }
    }
}
