using UnityEditor;

namespace Game.Gameplay.Editor
{
    /// <summary>Draws a level catalog with its levels as prefabs instead of address strings.</summary>
    [CustomEditor(typeof(LevelCatalog))]
    internal sealed class LevelCatalogEditor : UnityEditor.Editor
    {
        private LevelCatalogList _list;

        public override void OnInspectorGUI()
        {
            _list ??= new LevelCatalogList((LevelCatalog)target);
            _list.Draw();
            serializedObject.Update();
            DrawPropertiesExcluding(serializedObject, "m_Script", "levels");
            serializedObject.ApplyModifiedProperties();
        }
    }
}
