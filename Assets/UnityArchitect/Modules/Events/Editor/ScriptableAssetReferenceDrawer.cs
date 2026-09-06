using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.Events.Editor
{
    internal abstract class ScriptableAssetReferenceDrawer : PropertyDrawer
    {
        private const float CreateButtonWidth = 58f;
        private static readonly GUIContent CreateContent = new GUIContent(
            "Create",
            "Create a compatible project-owned ScriptableObject asset and " +
            "assign it to this field.");
        private static readonly GUIContent SchemaErrorContent = new GUIContent(
            "Scriptable asset references require an object reference field.");

        private FieldInfo _resolvedField;
        private Type _resolvedAssetType;

        public override void OnGUI(
            Rect position,
            SerializedProperty property,
            GUIContent label)
        {
            EditorGUI.BeginProperty(position, label, property);
            var contentScope = new EditorUiProperty.ContentScope(position);
            try
            {
                Rect contentPosition = contentScope.Position;
                if (property.propertyType !=
                    SerializedPropertyType.ObjectReference)
                {
                    EditorGUI.HelpBox(
                        contentPosition,
                        SchemaErrorContent.text,
                        MessageType.Error);
                    return;
                }

                Type assetType = GetResolvedAssetType();
                bool showCreate =
                    !property.hasMultipleDifferentValues &&
                    property.objectReferenceValue == null;
                EditorUiProperty.Layout layout =
                    EditorUiProperty.CalculateLayout(
                        contentPosition,
                        EditorGUIUtility.singleLineHeight,
                        EditorUiProperty.GetLabelWidth(label),
                        showCreate,
                        CreateButtonWidth);
                if (layout.Label.width > 0f)
                {
                    EditorGUI.LabelField(layout.Label, label);
                }

                using (EditorUiProperty.AuthoringBusyScope())
                {
                    EditorGUI.PropertyField(
                        layout.Control,
                        property,
                        GUIContent.none);

                    if (showCreate)
                    {
                        bool canCreate =
                            ScriptableAssetCreationUtility.CanMutate(property);
                        bool cacheReady =
                            ScriptableAssetCreationUtility
                                .TryHasCreatableType(
                                    assetType,
                                    out bool hasCreatableType);

                        using (new EditorGUI.DisabledScope(
                                   !canCreate ||
                                   !cacheReady ||
                                   !hasCreatableType))
                        {
                            if (GUI.Button(
                                    layout.Action,
                                    CreateContent,
                                    EditorStyles.miniButton))
                            {
                                ScriptableAssetCreationUtility
                                    .ShowCreateWorkflow(
                                        property,
                                        assetType);
                            }
                        }
                    }
                }
            }
            finally
            {
                contentScope.Dispose();
                EditorGUI.EndProperty();
            }
        }

        public override float GetPropertyHeight(
            SerializedProperty property,
            GUIContent label)
        {
            float availableWidth =
                EditorUiProperty.GetCurrentContentWidth();
            if (property.propertyType !=
                SerializedPropertyType.ObjectReference)
            {
                return EditorUiProperty.GetHelpBoxHeight(
                    SchemaErrorContent,
                    availableWidth);
            }

            bool showCreate =
                !property.hasMultipleDifferentValues &&
                property.objectReferenceValue == null;
            return EditorUiProperty.GetHeight(
                availableWidth,
                EditorGUIUtility.singleLineHeight,
                EditorUiProperty.GetLabelWidth(label),
                showCreate,
                CreateButtonWidth);
        }

        private Type GetResolvedAssetType()
        {
            if (Equals(_resolvedField, fieldInfo))
            {
                return _resolvedAssetType;
            }

            _resolvedField = fieldInfo;
            _resolvedAssetType =
                ScriptableAssetCreationUtility.ResolveFieldAssetType(
                    fieldInfo);
            return _resolvedAssetType;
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
