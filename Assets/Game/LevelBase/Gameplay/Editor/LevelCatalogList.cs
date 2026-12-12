using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace Game.Gameplay.Editor
{
    /// <summary>
    /// The level list of one <see cref="LevelCatalog"/>: each row shows the level prefab behind its address, accepts
    /// a dragged prefab (made Addressable on the way in), and opens or plays it. Rows reorder and remove with undo.
    /// Owned by the window or inspector that draws it; editor main thread only.
    /// </summary>
    internal sealed class LevelCatalogList
    {
        private const float ButtonWidth = 44f;
        private const float NumberWidth = 28f;
        private readonly LevelCatalog _catalog;
        private readonly SerializedObject _serialized;
        private readonly ReorderableList _list;
        private Vector2 _scroll;

        public LevelCatalogList(LevelCatalog catalog)
        {
            _catalog = catalog;
            _serialized = new SerializedObject(catalog);
            _list = new ReorderableList(_serialized, _serialized.FindProperty("levels"), true, true, true, true)
            {
                drawHeaderCallback = rect => EditorGUI.LabelField(rect, "Levels (drag level prefabs here)"),
                drawElementCallback = DrawRow,
                onAddCallback = list => AddSelectedOrEmpty(),
            };
        }

        public LevelCatalog Catalog => _catalog;

        public void Draw()
        {
            if (_catalog.UsesAddressFormat)
            {
                DrawFormatted();
                return;
            }

            DrawAddFolder();
            _serialized.Update();
            _list.DoLayoutList();
            _serialized.ApplyModifiedProperties();
            HandleDrop(GUILayoutUtility.GetLastRect());
        }

        // Levels named by the address format. Rows and status come from the last Refresh, so the inspector stays
        // fast with thousands of levels; only the visible rows are drawn.
        private void DrawFormatted()
        {
            EditorGUILayout.LabelField($"Levels ({_catalog.Count}, named by '{_catalog.AddressFormat}')",
                EditorStyles.boldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                DrawAddFolder();
                if (GUILayout.Button("Refresh", GUILayout.Width(80f)))
                {
                    LevelCheckCache.RefreshCatalog(_catalog);
                }
            }

            LevelCheckCache.CatalogCheck check = LevelCheckCache.Catalog(_catalog);
            if (LevelCheckCache.IsStale(check, _catalog))
            {
                EditorGUILayout.HelpBox(check == null ? "Press Refresh to check the levels."
                    : "The catalog or Addressables changed since the last check. Press Refresh.", MessageType.Warning);
            }

            if (check == null)
            {
                return;
            }

            if (check.FormatError != null)
            {
                EditorGUILayout.HelpBox(check.FormatError, MessageType.Error);
                return;
            }

            DrawStatus(check);
            DrawRows(check);
        }

        private void DrawAddFolder()
        {
            if (GUILayout.Button(new GUIContent("Add Level Folder...", "Makes the folder's prefabs Addressable by " +
                    "file name and names the levels by the number in those names (Level1, Level2, ...).")))
            {
                AddFolder();
            }
        }

        private static void DrawStatus(LevelCheckCache.CatalogCheck check)
        {
            int count = check.Addresses.Length;
            if (count == 0)
            {
                EditorGUILayout.HelpBox("Level Count is 0.", MessageType.Warning);
            }
            else if (check.Missing.Count == 0)
            {
                EditorGUILayout.HelpBox($"All {count} levels found.", MessageType.Info);
            }
            else
            {
                EditorGUILayout.HelpBox($"{count - check.Missing.Count}/{count} levels found. Missing: " +
                    LevelModeValidator.Levels(check.Missing) + ".", MessageType.Error);
            }
        }

        private void DrawRows(LevelCheckCache.CatalogCheck check)
        {
            const int visibleRows = 15;
            float line = EditorGUIUtility.singleLineHeight + 2f;
            int count = check.Addresses.Length;
            _scroll = EditorGUILayout.BeginScrollView(_scroll,
                GUILayout.Height(Mathf.Min(count, visibleRows) * line + 4f));
            Rect area = GUILayoutUtility.GetRect(0f, count * line, GUILayout.ExpandWidth(true));
            int first = Mathf.Max(0, Mathf.FloorToInt(_scroll.y / line));
            int last = Mathf.Min(count - 1, first + visibleRows + 1);
            for (int index = first; index <= last; index++)
            {
                var rect = new Rect(area.x, area.y + index * line, area.width, EditorGUIUtility.singleLineHeight);
                DrawLevel(rect, index, check.Addresses[index], check.Prefabs[index], false);
            }

            EditorGUILayout.EndScrollView();
        }

        private void AddFolder()
        {
            string absolute = EditorUtility.OpenFolderPanel("Level prefab folder", "Assets", string.Empty);
            string root = Application.dataPath.Substring(0, Application.dataPath.Length - "Assets".Length);
            if (string.IsNullOrEmpty(absolute) || !absolute.StartsWith(root, System.StringComparison.Ordinal))
            {
                return;
            }

            string message = LevelEditorActions.AddLevelFolder(_catalog, absolute.Substring(root.Length));
            _serialized.Update();
            LevelCheckCache.RefreshCatalog(_catalog);
            EditorUtility.DisplayDialog("Add level folder", message, "OK");
        }

        private void DrawRow(Rect rect, int index, bool active, bool focused)
        {
            rect.y += 2f;
            rect.height = EditorGUIUtility.singleLineHeight;
            string address = _list.serializedProperty.GetArrayElementAtIndex(index).stringValue;
            DrawLevel(rect, index, address, LevelEditorActions.PrefabAt(address), true);
        }

        private void DrawLevel(Rect rect, int index, string address, GameObject prefab, bool editable)
        {

            var number = new Rect(rect.x, rect.y, NumberWidth, rect.height);
            var play = new Rect(rect.xMax - ButtonWidth, rect.y, ButtonWidth, rect.height);
            var open = new Rect(play.x - ButtonWidth - 2f, rect.y, ButtonWidth, rect.height);
            var field = new Rect(number.xMax, rect.y, open.x - number.xMax - 4f, rect.height);

            Color color = GUI.color;
            if (prefab == null)
            {
                GUI.color = new Color(1f, 0.55f, 0.55f);
            }

            EditorGUI.LabelField(number, (index + 1).ToString());
            using (new EditorGUI.DisabledScope(!editable))
            using (var check = new EditorGUI.ChangeCheckScope())
            {
                var picked = (GameObject)EditorGUI.ObjectField(field, prefab, typeof(GameObject), false);
                if (editable && check.changed && picked != null)
                {
                    _serialized.ApplyModifiedProperties();
                    LevelEditorActions.SetLevel(_catalog, index, picked);
                    _serialized.Update();
                }
            }

            using (new EditorGUI.DisabledScope(prefab == null))
            {
                if (GUI.Button(open, "Open"))
                {
                    LevelEditorActions.Open(prefab);
                }

                if (GUI.Button(play, "Play"))
                {
                    LevelEditorActions.Play(prefab);
                }
            }

            GUI.color = color;
        }

        private void AddSelectedOrEmpty()
        {
            _serialized.ApplyModifiedProperties();
            if (Selection.activeGameObject != null && PrefabUtility.IsPartOfPrefabAsset(Selection.activeGameObject))
            {
                LevelEditorActions.SetLevel(_catalog, _catalog.Count, Selection.activeGameObject);
            }
            else
            {
                _list.serializedProperty.arraySize++;
                _list.serializedProperty.GetArrayElementAtIndex(_list.serializedProperty.arraySize - 1).stringValue =
                    string.Empty;
                _serialized.ApplyModifiedProperties();
            }

            _serialized.Update();
        }

        private void HandleDrop(Rect area)
        {
            Event current = Event.current;
            if ((current.type != EventType.DragUpdated && current.type != EventType.DragPerform) ||
                !area.Contains(current.mousePosition))
            {
                return;
            }

            DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
            if (current.type != EventType.DragPerform)
            {
                return;
            }

            DragAndDrop.AcceptDrag();
            _serialized.ApplyModifiedProperties();
            foreach (Object dragged in DragAndDrop.objectReferences)
            {
                if (dragged is GameObject prefab && PrefabUtility.IsPartOfPrefabAsset(prefab))
                {
                    LevelEditorActions.SetLevel(_catalog, _catalog.Count, prefab);
                }
            }

            _serialized.Update();
            current.Use();
        }
    }
}
