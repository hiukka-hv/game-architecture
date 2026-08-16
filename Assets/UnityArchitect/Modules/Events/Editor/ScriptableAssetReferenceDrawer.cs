using System;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Events.Editor
{
    internal abstract class ScriptableAssetReferenceDrawer : PropertyDrawer
    {
        private const float CreateButtonWidth = 58f;

        public override void OnGUI(
            Rect position,
            SerializedProperty property,
            GUIContent label)
        {
            EditorGUI.BeginProperty(position, label, property);

            Type assetType =
                ScriptableAssetCreationUtility.ResolveFieldAssetType(
                    fieldInfo);
            bool showCreate =
                property.objectReferenceValue == null;
            Rect fieldRect = position;

            if (showCreate)
            {
                fieldRect.width = Mathf.Max(
                    0f,
                    position.width - CreateButtonWidth - 4f);
            }

            EditorGUI.PropertyField(fieldRect, property, label);

            if (showCreate)
            {
                Rect buttonRect = new Rect(
                    fieldRect.xMax + 4f,
                    position.y,
                    CreateButtonWidth,
                    EditorGUIUtility.singleLineHeight);
                bool canCreate =
                    ScriptableAssetCreationUtility.CanMutate(property) &&
                    ScriptableAssetCreationUtility.HasCreatableType(
                        assetType);

                using (new EditorGUI.DisabledScope(!canCreate))
                {
                    if (GUI.Button(buttonRect, "Create"))
                    {
                        ScriptableAssetCreationUtility.ShowCreateWorkflow(
                            property,
                            assetType);
                    }
                }
            }

            EditorGUI.EndProperty();
        }
    }

    [CustomPropertyDrawer(typeof(ScriptableEventChannelBase), true)]
    internal sealed class ScriptableEventChannelReferenceDrawer :
        ScriptableAssetReferenceDrawer
    {
    }

    [CustomPropertyDrawer(typeof(ScriptableVariableBase), true)]
    internal sealed class ScriptableVariableReferenceDrawer :
        ScriptableAssetReferenceDrawer
    {
    }
}
