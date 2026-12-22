using UnityEditor;

namespace Game.Gameplay.Editor
{
    /// <summary>
    /// Draws a level catalog: how levels are named first, then its levels as prefabs with their status, then the loop
    /// settings and a finder for the catalog level any player level plays.
    /// </summary>
    [CustomEditor(typeof(LevelCatalog))]
    internal sealed class LevelCatalogEditor : UnityEditor.Editor
    {
        private static readonly string[] Naming = { "addressFormat", "levelCount", "overrides" };
        private LevelCatalogList _list;
        private LevelCatalogFind _find;
        private LevelLoopOrderView _loopOrder;

        public override void OnInspectorGUI()
        {
            var catalog = (LevelCatalog)target;
            _list ??= new LevelCatalogList(catalog);
            _find ??= new LevelCatalogFind(catalog);
            _loopOrder ??= new LevelLoopOrderView(catalog);

            serializedObject.Update();
            foreach (string name in Naming)
            {
                EditorGUILayout.PropertyField(serializedObject.FindProperty(name));
            }

            serializedObject.ApplyModifiedProperties();
            EditorGUILayout.Space();
            _list.Draw();
            EditorGUILayout.Space();
            serializedObject.Update();
            DrawPropertiesExcluding(serializedObject, "m_Script", "levels", Naming[0], Naming[1], Naming[2]);
            serializedObject.ApplyModifiedProperties();
            _loopOrder.Draw();
            EditorGUILayout.Space();
            _find.Draw();
        }
    }
}
