using System;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Events.Editor
{
    /// <summary>
    /// The "Create" button shown next to an empty Scriptable asset field.
    /// </summary>
    internal static class ScriptableCreateButton
    {
        public const float Width = 58f;

        public static void Draw(Rect position, SerializedProperty property, Type assetType, GUIContent content)
        {
            bool canCreate = ScriptableAssetCreationUtility.CanMutate(property);
            bool cacheReady = ScriptableAssetCreationUtility.TryHasCreatableType(assetType, out bool hasCreatableType);

            using (new EditorGUI.DisabledScope(!canCreate || !cacheReady || !hasCreatableType))
            {
                if (GUI.Button(position, content, EditorStyles.miniButton))
                {
                    ScriptableAssetCreationUtility.ShowCreateWorkflow(property, assetType);
                }
            }
        }
    }
}
