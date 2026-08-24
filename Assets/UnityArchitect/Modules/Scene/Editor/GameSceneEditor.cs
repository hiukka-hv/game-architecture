using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Scene.Editor
{
    [CustomEditor(typeof(GameScene))]
    internal sealed class GameSceneEditor : UnityEditor.Editor
    {
        private SerializedProperty _id;
        private SerializedProperty _address;
        private SerializedProperty _persistent;

        private void OnEnable()
        {
            _id = serializedObject.FindProperty("id");
            _address = serializedObject.FindProperty("address");
            _persistent = serializedObject.FindProperty("persistent");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            EditorGUILayout.LabelField(
                "Scene Identity",
                EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(_id);
            DrawRegistration();
            EditorGUILayout.PropertyField(_persistent);

            serializedObject.ApplyModifiedProperties();
        }

        private void DrawRegistration()
        {
            GameScene scene = (GameScene)target;
            bool resolved = SceneCatalogEditorUtility.TryResolveScene(
                scene,
                out SceneAsset sceneAsset,
                out string scenePath,
                out string groupName,
                out string error);

            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.PrefixLabel("Scene Asset");
                string buttonLabel = resolved
                    ? $"{sceneAsset.name}  ·  {scene.Address}"
                    : string.IsNullOrWhiteSpace(scene.Address)
                        ? "Select Addressable Scene..."
                        : $"Missing: {scene.Address}";
                if (EditorGUILayout.DropdownButton(
                        new GUIContent(buttonLabel),
                        FocusType.Keyboard,
                        EditorStyles.popup))
                {
                    Rect buttonRect = GUILayoutUtility.GetLastRect();
                    PopupWindow.Show(
                        buttonRect,
                        new GameSceneAddressPicker(
                            SceneCatalogEditorUtility.GetSceneOptions(),
                            scene.Address,
                            value => ApplyAddress(value)));
                }
            }

            if (resolved)
            {
                EditorGUILayout.LabelField(
                    $"{groupName}  ·  {scenePath}",
                    EditorStyles.miniLabel);
            }
            else
            {
                EditorGUILayout.HelpBox(
                    error,
                    MessageType.Warning);
            }

            SceneCatalog catalog =
                SceneCatalogEditorUtility.FindDefaultCatalog();
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(!resolved ||
                           EditorApplication.isPlayingOrWillChangePlaymode))
                {
                    if (GUILayout.Button("Open Scene"))
                    {
                        SceneCatalogEditorUtility.OpenScene(scene);
                    }

                    if (GUILayout.Button("Play via Bootstrap"))
                    {
                        SceneCatalogPlayModeCoordinator.Play(scene);
                    }
                }

                using (new EditorGUI.DisabledScope(!resolved))
                {
                    if (GUILayout.Button("Ping", GUILayout.Width(52f)))
                    {
                        EditorGUIUtility.PingObject(sceneAsset);
                    }
                }
            }

            using (new EditorGUI.DisabledScope(
                       EditorApplication.isPlayingOrWillChangePlaymode))
            {
                string label = catalog == null
                    ? "Open Scene Catalog"
                    : "Repair Scene Registration...";
                if (!GUILayout.Button(label))
                {
                    return;
                }

                if (catalog == null)
                {
                    SceneCatalogWindow.Open();
                    return;
                }

                SceneAuthoringWizard.OpenRepair(catalog, scene);
            }
        }

        private void ApplyAddress(string address)
        {
            serializedObject.Update();
            _address.stringValue = address ?? string.Empty;
            serializedObject.ApplyModifiedProperties();
            SceneCatalogEditorUtility.InvalidateCaches();
        }
    }
}
