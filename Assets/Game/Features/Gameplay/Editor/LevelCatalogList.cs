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

            _serialized.Update();
            _list.DoLayoutList();
            _serialized.ApplyModifiedProperties();
            HandleDrop(GUILayoutUtility.GetLastRect());
        }

        // Levels named by the address format: read-only rows (change the prefab's address or add an override),
        // and a command that addresses a whole folder of level prefabs at once.
        private void DrawFormatted()
        {
            EditorGUILayout.LabelField($"Levels ({_catalog.Count}, named by '{_catalog.AddressFormat}')",
                EditorStyles.boldLabel);
            if (GUILayout.Button("Address Level Prefabs From Folder..."))
            {
                AddressFolder();
            }

            var addresses = new string[_catalog.Count];
            var missing = new System.Collections.Generic.List<string>();
            try
            {
                for (int number = 1; number <= addresses.Length; number++)
                {
                    addresses[number - 1] = _catalog.AddressAt(number);
                    if (LevelEditorActions.PrefabAt(addresses[number - 1]) == null)
                    {
                        missing.Add($"{number} ({addresses[number - 1]})");
                    }
                }
            }
            catch (System.FormatException)
            {
                EditorGUILayout.HelpBox("The address format is malformed; use {0} for the level number, " +
                    "e.g. level-{0:000}.", MessageType.Error);
                return;
            }

            DrawStatus(addresses.Length, missing);
            for (int index = 0; index < addresses.Length; index++)
            {
                DrawLevel(EditorGUILayout.GetControlRect(), index, addresses[index], false);
            }
        }

        // One line saying whether every level has a prefab, and which ones do not.
        private static void DrawStatus(int count, System.Collections.Generic.List<string> missing)
        {
            if (count == 0)
            {
                EditorGUILayout.HelpBox("Level Count is 0.", MessageType.Warning);
            }
            else if (missing.Count == 0)
            {
                EditorGUILayout.HelpBox($"All {count} levels found.", MessageType.Info);
            }
            else
            {
                const int shown = 10;
                string list = string.Join(", ", missing.GetRange(0, System.Math.Min(shown, missing.Count)));
                string more = missing.Count > shown ? $" and {missing.Count - shown} more" : string.Empty;
                EditorGUILayout.HelpBox($"{count - missing.Count}/{count} levels found. Missing: {list}{more}.",
                    MessageType.Error);
            }
        }

        private void AddressFolder()
        {
            string absolute = EditorUtility.OpenFolderPanel("Level prefab folder", "Assets", string.Empty);
            string root = Application.dataPath.Substring(0, Application.dataPath.Length - "Assets".Length);
            if (string.IsNullOrEmpty(absolute) || !absolute.StartsWith(root, System.StringComparison.Ordinal))
            {
                return;
            }

            string folder = absolute.Substring(root.Length);
            if (!EditorUtility.DisplayDialog("Address level prefabs",
                    $"Give every prefab in '{folder}', sorted by name, the address '{_catalog.AddressFormat}' names " +
                    "for its position, and set the level count to match? Existing addresses of those prefabs change.",
                    "Address", "Cancel"))
            {
                return;
            }

            int count = LevelEditorActions.AddressFolderByFormat(_catalog, folder);
            _serialized.Update();
            Debug.Log($"Level catalog '{_catalog.name}' now names {count} levels from '{folder}'.", _catalog);
        }

        private void DrawRow(Rect rect, int index, bool active, bool focused)
        {
            rect.y += 2f;
            rect.height = EditorGUIUtility.singleLineHeight;
            DrawLevel(rect, index, _list.serializedProperty.GetArrayElementAtIndex(index).stringValue, true);
        }

        private void DrawLevel(Rect rect, int index, string address, bool editable)
        {
            GameObject prefab = LevelEditorActions.PrefabAt(address);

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
