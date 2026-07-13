using Game.Bootstrap;
using UnityEditor;
using UnityEngine;
using UnityArchitect.GameFlow.Scene;

namespace Game.Editor
{
    [CustomEditor(typeof(SceneCatalog))]
    public sealed class SceneCatalogEditor :
        UnityEditor.Editor
    {
        private SerializedProperty _scenes;

        private void OnEnable()
        {
            _scenes =
                serializedObject.FindProperty("scenes");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            EditorGUILayout.HelpBox(
                "Scene definitions are stored inside this catalog. " +
                "Reorder them here and reference them directly from flow steps.",
                MessageType.Info);

            for (int index = 0;
                 index < _scenes.arraySize;
                 index++)
            {
                if (DrawScene(index))
                {
                    GUIUtility.ExitGUI();
                }

                EditorGUILayout.Space(4f);
            }

            if (GUILayout.Button("Add Scene"))
            {
                AddScene();
                GUIUtility.ExitGUI();
            }

            serializedObject.ApplyModifiedProperties();
        }

        private bool DrawScene(
            int index)
        {
            SerializedProperty property =
                _scenes.GetArrayElementAtIndex(index);

            GameScene scene =
                property.objectReferenceValue as GameScene;

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.BeginHorizontal();

            EditorGUILayout.PropertyField(
                property,
                new GUIContent($"Scene {index + 1}"));

            using (new EditorGUI.DisabledScope(index == 0))
            {
                if (GUILayout.Button("▲", GUILayout.Width(28f)))
                {
                    _scenes.MoveArrayElement(index, index - 1);
                    serializedObject.ApplyModifiedProperties();
                    EditorGUILayout.EndHorizontal();
                    EditorGUILayout.EndVertical();
                    return true;
                }
            }

            using (new EditorGUI.DisabledScope(
                       index == _scenes.arraySize - 1))
            {
                if (GUILayout.Button("▼", GUILayout.Width(28f)))
                {
                    _scenes.MoveArrayElement(index, index + 1);
                    serializedObject.ApplyModifiedProperties();
                    EditorGUILayout.EndHorizontal();
                    EditorGUILayout.EndVertical();
                    return true;
                }
            }

            if (GUILayout.Button("×", GUILayout.Width(28f)))
            {
                EditorGUILayout.EndHorizontal();
                EditorGUILayout.EndVertical();
                RemoveScene(index, scene);
                return true;
            }

            EditorGUILayout.EndHorizontal();

            if (scene != null)
            {
                DrawInlineObject(scene);
            }

            EditorGUILayout.EndVertical();
            return false;
        }

        private void AddScene()
        {
            serializedObject.Update();

            GameScene scene =
                ScriptableObject.CreateInstance<GameScene>();

            scene.name = CreateUniqueSceneName();
            scene.hideFlags = HideFlags.HideInHierarchy;

            Undo.RegisterCreatedObjectUndo(scene, "Add Game Scene");
            AssetDatabase.AddObjectToAsset(scene, target);

            int index = _scenes.arraySize;
            _scenes.InsertArrayElementAtIndex(index);
            _scenes.GetArrayElementAtIndex(index).objectReferenceValue = scene;

            serializedObject.ApplyModifiedProperties();
            EditorUtility.SetDirty(target);
            AssetDatabase.ImportAsset(AssetDatabase.GetAssetPath(target));
        }

        private string CreateUniqueSceneName()
        {
            UnityEngine.Object[] assets =
                AssetDatabase.LoadAllAssetsAtPath(
                    AssetDatabase.GetAssetPath(target));

            string[] names = new string[assets.Length];

            for (int index = 0;
                 index < assets.Length;
                 index++)
            {
                names[index] = assets[index].name;
            }

            return ObjectNames.GetUniqueName(names, "NewScene");
        }

        private void RemoveScene(
            int index,
            GameScene scene)
        {
            SerializedProperty element =
                _scenes.GetArrayElementAtIndex(index);

            element.objectReferenceValue = null;
            _scenes.DeleteArrayElementAtIndex(index);
            serializedObject.ApplyModifiedProperties();

            if (scene != null &&
                CountReferences(scene) == 0 &&
                AssetDatabase.GetAssetPath(scene) ==
                AssetDatabase.GetAssetPath(target))
            {
                Undo.DestroyObjectImmediate(scene);
                EditorUtility.SetDirty(target);
            }
        }

        private int CountReferences(
            GameScene scene)
        {
            serializedObject.Update();
            int count = 0;

            for (int index = 0;
                 index < _scenes.arraySize;
                 index++)
            {
                if (_scenes.GetArrayElementAtIndex(index)
                        .objectReferenceValue == scene)
                {
                    count++;
                }
            }

            return count;
        }

        private static void DrawInlineObject(
            UnityEngine.Object value)
        {
            SerializedObject child =
                new SerializedObject(value);

            child.Update();

            SerializedProperty iterator =
                child.GetIterator();

            bool enterChildren = true;

            while (iterator.NextVisible(enterChildren))
            {
                enterChildren = false;

                if (iterator.propertyPath == "m_Script")
                {
                    continue;
                }

                EditorGUILayout.PropertyField(iterator, true);
            }

            if (child.ApplyModifiedProperties())
            {
                EditorUtility.SetDirty(value);
            }
        }
    }
}
