using System.Runtime.CompilerServices;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

[assembly: InternalsVisibleTo("UnityArchitect.Platforms.Unity.Scene.Tests")]

namespace UnityArchitect.Platforms.Unity.Scene.Editor
{
    [CustomEditor(typeof(GameScene))]
    internal sealed class GameSceneEditor : UnityEditor.Editor
    {
        private SerializedProperty _id;
        private SerializedProperty _address;
        private SerializedProperty _persistent;
        private string _selectionError;

        private void OnEnable()
        {
            _id = serializedObject.FindProperty("id");
            _address = serializedObject.FindProperty("address");
            _persistent = serializedObject.FindProperty("persistent");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            using (EditorUiPage.Card("Scene Identity"))
            {
                EditorGUILayout.PropertyField(_id);
                DrawRegistration();
                EditorGUILayout.PropertyField(_persistent);

                serializedObject.ApplyModifiedProperties();
                if (!string.IsNullOrEmpty(_selectionError))
                {
                    EditorGUILayout.HelpBox(_selectionError, MessageType.Warning);
                }
            }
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

            using (EditorUiProperty.AuthoringBusyScope())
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
                    _selectionError = null;
                    serializedObject.ApplyModifiedProperties();
                    EditorUiSelectionSnapshot snapshot = new EditorUiSelectionSnapshot(target);
                    SceneCatalogEditorUtility.SceneOption[] options =
                        SceneCatalogEditorUtility.GetSceneOptions();
                    Rect buttonRect = GUILayoutUtility.GetLastRect();
                    PopupWindow.Show(
                        buttonRect,
                        new GameSceneAddressPicker(
                            options,
                            scene.Address,
                            value => ApplyAddress(value, options, snapshot)));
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

            if (catalog == null)
            {
                EditorUiPage.Hint(
                    "Select a catalog in Scene Catalog to author registration. The Scenes menu uses the same selection.");
            }

            using (EditorUiPage.Card("Scene Actions"))
            {
                bool readOnly = resolved && SceneCatalogEditorUtility.IsReadOnlyScene(scenePath);
                if (readOnly)
                {
                    EditorUiPage.Hint(SceneCatalogEditorUtility.ReadOnlySceneMessage);
                }

                using (new EditorGUI.DisabledScope(!resolved || readOnly ||
                           EditorApplication.isPlayingOrWillChangePlaymode))
                {
                    if (EditorUiLayout.PrimaryButton("Open Scene"))
                    {
                        SceneCatalogEditorUtility.OpenScene(scene);
                    }
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    using (new EditorGUI.DisabledScope(!resolved ||
                               EditorApplication.isPlayingOrWillChangePlaymode))
                    {
                        if (EditorUiLayout.CompactButton(
                                "Play",
                                EditorUiMetrics.CompactActionWidth,
                                "Play this scene through Bootstrap."))
                        {
                            SceneCatalogPlayModeCoordinator.Play(scene);
                        }
                    }

                    using (new EditorGUI.DisabledScope(!resolved))
                    {
                        if (EditorUiLayout.CompactButton(
                                "Ping",
                                EditorUiMetrics.CompactActionWidth,
                                "Reveal this Scene asset."))
                        {
                            EditorGUIUtility.PingObject(sceneAsset);
                        }
                    }
                }

                using (new EditorGUI.DisabledScope(
                           EditorApplication.isPlayingOrWillChangePlaymode))
                {
                    EditorUiLayout.DrawSectionHeader("Catalog Registration");
                    string label = catalog == null
                        ? "Open Scene Catalog"
                        : "Repair Scene Registration...";
                    if (!EditorUiLayout.PrimaryButton(label))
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
        }

        private bool ApplyAddress(
            string address,
            SceneCatalogEditorUtility.SceneOption[] originalOptions,
            EditorUiSelectionSnapshot snapshot)
        {
            if (this == null || target == null || !snapshot.IsCurrent())
            {
                _selectionError = "Scene selection changed. Reopen the Addressable Scene picker.";
                return false;
            }

            SceneAsset originalAsset = null;
            foreach (SceneCatalogEditorUtility.SceneOption option in originalOptions)
            {
                if (option.Address == address)
                {
                    originalAsset = option.Asset;
                }
            }

            SceneCatalogEditorUtility.InvalidateCaches();
            foreach (SceneCatalogEditorUtility.SceneOption option in SceneCatalogEditorUtility.GetSceneOptions())
            {
                if (originalAsset != null && option.Address == address && option.Asset == originalAsset)
                {
                    EditorUiProperty.ApplyStringToTargets(
                        new[] { target }, "address", address, "Select Addressable Scene");
                    serializedObject.Update();
                    Repaint();
                    return true;
                }
            }

            _selectionError = "The selected address no longer uniquely resolves to the original scene. Reopen the picker.";
            Repaint();
            return false;
        }
    }
}
