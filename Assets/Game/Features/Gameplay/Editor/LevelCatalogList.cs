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
            _serialized.Update();
            _list.DoLayoutList();
            _serialized.ApplyModifiedProperties();
            HandleDrop(GUILayoutUtility.GetLastRect());
        }

        private void DrawRow(Rect rect, int index, bool active, bool focused)
        {
            rect.y += 2f;
            rect.height = EditorGUIUtility.singleLineHeight;
            string address = _list.serializedProperty.GetArrayElementAtIndex(index).stringValue;
            GameObject prefab = LevelEditorActions.PrefabAt(address);

            var number = new Rect(rect.x, rect.y, NumberWidth, rect.height);
            var play = new Rect(rect.xMax - ButtonWidth, rect.y, ButtonWidth, rect.height);
            var open = new Rect(play.x - ButtonWidth - 2f, rect.y, ButtonWidth, rect.height);
            var field = new Rect(number.xMax, rect.y, open.x - number.xMax - 4f, rect.height);

            EditorGUI.LabelField(number, (index + 1).ToString());
            using (var check = new EditorGUI.ChangeCheckScope())
            {
                var picked = (GameObject)EditorGUI.ObjectField(field, prefab, typeof(GameObject), false);
                if (check.changed && picked != null)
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
