using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnityArchitect.Platforms.Unity.Transition;

namespace Game.Foundation.Editor
{
    public static class ConsumerCustomizationProof
    {
        public static void Apply()
        {
            TransitionConfig config = AssetDatabase.LoadAssetAtPath<TransitionConfig>(
                "Assets/Game/Configs/TransitionConfig.asset");
            if (config == null)
            {
                throw new InvalidOperationException("Create the starter first.");
            }

            SerializedObject serialized = new SerializedObject(config);
            serialized.FindProperty("revealDuration").floatValue = 0.12f;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            UnityEngine.SceneManagement.Scene scene = EditorSceneManager.OpenScene(
                "Assets/Game/Scenes/Entry.unity");
            Text label = UnityEngine.Object.FindFirstObjectByType<Text>();
            if (label == null)
            {
                throw new InvalidOperationException("Entry presentation is missing.");
            }

            label.text = "Consumer-owned entry";
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            EditorSceneManager.OpenScene("Assets/Game/Scenes/Bootstrap.unity");
            Debug.Log("[FoundationConsumer] Applied project-owned policy and presentation changes.");
        }
    }
}
