using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Game.Gameplay.Editor
{
    /// <summary>
    /// Window > Game > Levels: pick a mode, edit its level catalog by dragging level prefabs, see the mode's
    /// authoring issues, and open, play or export, import and view the data of the selected level. Editor main
    /// thread only.
    /// </summary>
    internal sealed class LevelEditorWindow : EditorWindow
    {
        [SerializeField] private string modeId;
        private LevelCatalogList _list;
        private Vector2 _scroll;

        [MenuItem("Window/Game/Levels")]
        public static void ShowWindow() => GetWindow<LevelEditorWindow>("Levels");

        /// <summary>Opens the window on a mode.</summary>
        public static void Show(LevelModeDefinition mode)
        {
            LevelEditorWindow window = GetWindow<LevelEditorWindow>("Levels");
            window.modeId = mode != null ? mode.ModeId : null;
            window._list = null;
        }

        private void OnSelectionChange() => Repaint();

        private void OnGUI()
        {
            IReadOnlyList<LevelModeDefinition> modes = LevelEditorActions.Modes();
            if (modes.Count == 0)
            {
                EditorGUILayout.HelpBox("No Level Mode asset exists. Create one with Game > Gameplay > Level Mode.",
                    MessageType.Info);
                return;
            }

            LevelModeDefinition mode = DrawModePicker(modes);
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            DrawCatalog(mode);
            EditorGUILayout.Space();
            DrawSelectedLevel();
            EditorGUILayout.EndScrollView();
        }

        private LevelModeDefinition DrawModePicker(IReadOnlyList<LevelModeDefinition> modes)
        {
            int index = Mathf.Max(0, modes.ToList().FindIndex(mode => mode.ModeId == modeId));
            using (new EditorGUILayout.HorizontalScope())
            {
                index = EditorGUILayout.Popup("Mode", index, modes.Select(mode => mode.ModeId).ToArray());
                if (GUILayout.Button("Select", GUILayout.Width(60f)))
                {
                    Selection.activeObject = modes[index];
                }
            }

            modeId = modes[index].ModeId;
            return modes[index];
        }

        private void DrawCatalog(LevelModeDefinition mode)
        {
            if (mode.Levels == null)
            {
                EditorGUILayout.HelpBox("This mode has no Level Catalog. Assign one on the mode to list its levels.",
                    MessageType.Info);
                return;
            }

            if (_list == null || _list.Catalog != mode.Levels)
            {
                _list = new LevelCatalogList(mode.Levels);
            }

            _list.Draw();
            IReadOnlyList<string> issues = LevelModeValidator.Check(mode);
            if (issues.Count > 0)
            {
                EditorGUILayout.HelpBox(string.Join("\n", issues), MessageType.Warning);
            }
        }

        private static void DrawSelectedLevel()
        {
            GameObject prefab = SelectedLevelPrefab();
            EditorGUILayout.LabelField("Selected level", EditorStyles.boldLabel);
            if (prefab == null)
            {
                EditorGUILayout.HelpBox("Select a level prefab, or open one in Prefab Mode.", MessageType.None);
                return;
            }

            LevelPrefabPanel.Draw(prefab);
        }

        // The level open in Prefab Mode, else the prefab asset selected in the Project window.
        internal static GameObject SelectedLevelPrefab()
        {
            PrefabStage stage = PrefabStageUtility.GetCurrentPrefabStage();
            if (stage != null)
            {
                return AssetDatabase.LoadAssetAtPath<GameObject>(stage.assetPath);
            }

            GameObject selected = Selection.activeGameObject;
            return selected != null && PrefabUtility.IsPartOfPrefabAsset(selected) ? selected.transform.root.gameObject
                : null;
        }
    }
}
