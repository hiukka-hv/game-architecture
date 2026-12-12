using UnityEditor;
using UnityEngine;

namespace Game.Gameplay.Editor
{
    /// <summary>
    /// Finds what a player level plays: type any level number (past the end it follows the loop settings) to see
    /// its catalog level, address and prefab, and ping, open or play it. Owned by the catalog inspector; editor main
    /// thread only.
    /// </summary>
    internal sealed class LevelCatalogFind
    {
        private readonly LevelCatalog _catalog;
        private int _level = 1;

        public LevelCatalogFind(LevelCatalog catalog)
        {
            _catalog = catalog;
        }

        public void Draw()
        {
            EditorGUILayout.LabelField("Find Level", EditorStyles.boldLabel);
            _level = Mathf.Max(1, EditorGUILayout.IntField("Player Level", _level));
            if (!_catalog.Has(_level))
            {
                EditorGUILayout.HelpBox(_catalog.Count == 0 ? "The catalog has no levels."
                    : $"The campaign ends after level {_catalog.Count} (no loop).", MessageType.Info);
                return;
            }

            int catalogNumber;
            string address;
            try
            {
                catalogNumber = _catalog.IndexOf(_level) + 1;
                address = _catalog.AddressAt(catalogNumber);
            }
            catch (System.FormatException)
            {
                EditorGUILayout.HelpBox("The address format is malformed.", MessageType.Error);
                return;
            }

            GameObject prefab = LevelEditorActions.PrefabAt(address);
            string plays = catalogNumber == _level ? $"catalog level {catalogNumber}"
                : $"catalog level {catalogNumber} (looped)";
            EditorGUILayout.LabelField("Plays", $"{plays}  ·  {address}");
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(true))
                {
                    EditorGUILayout.ObjectField(prefab, typeof(GameObject), false);
                }

                using (new EditorGUI.DisabledScope(prefab == null))
                {
                    if (GUILayout.Button("Ping", GUILayout.Width(44f)))
                    {
                        EditorGUIUtility.PingObject(prefab);
                        Selection.activeObject = prefab;
                    }

                    if (GUILayout.Button("Open", GUILayout.Width(44f)))
                    {
                        LevelEditorActions.Open(prefab);
                    }

                    if (GUILayout.Button("Play", GUILayout.Width(44f)))
                    {
                        LevelEditorActions.Play(prefab);
                    }
                }
            }

            if (prefab == null)
            {
                EditorGUILayout.HelpBox($"No level prefab has the address '{address}'.", MessageType.Error);
            }
        }
    }
}
