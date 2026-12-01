using Game.Persistent;
using UnityEditor;

namespace Game.Editor
{
    [CustomEditor(typeof(PlayerLoginProviderConfig), true)]
    public sealed class PlayerLoginProviderConfigEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            using (new EditorGUI.DisabledScope(
                EditorApplication.isPlayingOrWillChangePlaymode ||
                EditorApplication.isCompiling ||
                EditorApplication.isUpdating))
            {
                DrawDefaultInspector();
            }
            EditorGUILayout.HelpBox("Choose enabled platforms on each cloud's login entry. " +
                "This provider asset can be shared by multiple clouds.", MessageType.Info);
        }
    }
}
