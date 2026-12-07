using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Game.Gameplay.Editor
{
    /// <summary>
    /// The level panel drawn at the top of the Inspector for a level prefab (selected in the Project window or open
    /// in Prefab Mode) and in the Levels window: where the level is used, and play, open, and level data JSON
    /// commands. A prefab counts as a level when a catalog lists it or it holds level data. Editor main thread only.
    /// </summary>
    [InitializeOnLoad]
    internal static class LevelPrefabPanel
    {
        static LevelPrefabPanel()
        {
            UnityEditor.Editor.finishedDefaultHeaderGUI += OnHeader;
        }

        public static void Draw(GameObject prefab)
        {
            string address = LevelEditorActions.AddressOf(prefab);
            IReadOnlyList<(LevelModeDefinition Mode, int Number)> placements = LevelEditorActions.Placements(address);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField("Level", Describe(address, placements), EditorStyles.wordWrappedLabel);
                using (new EditorGUILayout.HorizontalScope())
                {
                    using (new EditorGUI.DisabledScope(address == null))
                    {
                        if (GUILayout.Button("Play"))
                        {
                            LevelEditorActions.Play(prefab);
                        }
                    }

                    if (GUILayout.Button("Open"))
                    {
                        LevelEditorActions.Open(prefab);
                    }

                    if (GUILayout.Button("Levels Window"))
                    {
                        LevelEditorWindow.Show(placements.Count > 0 ? placements[0].Mode : null);
                    }
                }

                DrawData(prefab);
            }
        }

        private static void DrawData(GameObject prefab)
        {
            GameObject root = OpenRoot(prefab) ?? prefab;
            if (!LevelEditorActions.HasLevelData(root))
            {
                EditorGUILayout.LabelField("No level data components; JSON export is unavailable.",
                    EditorStyles.miniLabel);
                return;
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Export JSON"))
                {
                    LevelEditorActions.ExportJson(root);
                }

                if (GUILayout.Button("Import JSON"))
                {
                    LevelEditorActions.ImportJson(prefab);
                }

                if (GUILayout.Button(new GUIContent("View JSON", "Apply a file in Prefab Mode without saving")))
                {
                    LevelEditorActions.ViewJson(prefab);
                }
            }
        }

        private static void OnHeader(UnityEditor.Editor editor)
        {
            if (editor.targets.Length != 1 || !(editor.target is GameObject target))
            {
                return;
            }

            GameObject prefab = PrefabOf(target);
            if (prefab != null && IsLevel(prefab))
            {
                Draw(prefab);
            }
        }

        // The prefab asset for a selected prefab asset root or for the root of the open prefab stage.
        private static GameObject PrefabOf(GameObject target)
        {
            if (PrefabUtility.IsPartOfPrefabAsset(target) && target.transform.parent == null)
            {
                return target;
            }

            PrefabStage stage = PrefabStageUtility.GetCurrentPrefabStage();
            return stage != null && stage.prefabContentsRoot == target
                ? AssetDatabase.LoadAssetAtPath<GameObject>(stage.assetPath) : null;
        }

        private static bool IsLevel(GameObject prefab) =>
            LevelEditorActions.HasLevelData(prefab) ||
            LevelEditorActions.Placements(LevelEditorActions.AddressOf(prefab)).Count > 0;

        private static GameObject OpenRoot(GameObject prefab)
        {
            PrefabStage stage = PrefabStageUtility.GetCurrentPrefabStage();
            return stage != null && stage.assetPath == AssetDatabase.GetAssetPath(prefab) ? stage.prefabContentsRoot
                : null;
        }

        private static string Describe(string address, IReadOnlyList<(LevelModeDefinition Mode, int Number)> placed)
        {
            if (address == null)
            {
                return "Not Addressable. Drag it into a mode's level list in the Levels window.";
            }

            return placed.Count == 0
                ? $"{address} (in no level catalog)"
                : address + " — " + string.Join(", ", placed.Select(item => $"{item.Mode.ModeId} level {item.Number}"));
        }
    }
}
