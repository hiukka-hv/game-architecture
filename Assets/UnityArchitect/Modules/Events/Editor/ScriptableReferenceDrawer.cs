using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.Events.Editor
{
    [CustomPropertyDrawer(typeof(ScriptableReferenceBase), true)]
    internal sealed class ScriptableReferenceDrawer : PropertyDrawer
    {
        private const float ModeWidth = 82f;
        private const float CreateButtonWidth = 58f;
        private const float CompositeMinimumControlWidth =
            ModeWidth +
            EditorUiMetrics.InlineSpacing +
            EditorUiMetrics.PropertyMinimumControlWidth;

        private static readonly GUIContent CreateContent = new GUIContent(
            "Create",
            "Create a compatible project-owned variable asset and assign " +
            "it to this reference.");
        private static readonly GUIContent MissingVariableContent =
            new GUIContent(
                "Variable asset is required. Create one or assign an " +
                "existing compatible variable.");
        private static readonly GUIContent SchemaErrorContent = new GUIContent(
            "Scriptable Reference serialization is incomplete.");

        private FieldInfo _resolvedField;
        private Type _resolvedVariableType;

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
                SerializedProperty mode =
                    property.FindPropertyRelative("mode");
                SerializedProperty constant =
                    property.FindPropertyRelative("constantValue");
                SerializedProperty variable =
                    property.FindPropertyRelative("variable");

                if (mode == null || constant == null || variable == null)
                {
                    EditorGUI.HelpBox(
                        contentPosition,
                        SchemaErrorContent.text,
                        MessageType.Error);
                    return;
                }

                bool mixedMode = mode.hasMultipleDifferentValues;
                bool useVariable =
                    !mixedMode &&
                    mode.enumValueIndex ==
                    (int)ScriptableReferenceMode.Variable;
                bool missingVariable =
                    useVariable &&
                    !variable.hasMultipleDifferentValues &&
                    variable.objectReferenceValue == null;
                float valueHeight = mixedMode
                    ? EditorGUIUtility.singleLineHeight
                    : EditorGUI.GetPropertyHeight(
                        useVariable ? variable : constant,
                        true);
                float messageHeight = missingVariable
                    ? EditorUiProperty.GetHelpBoxHeight(
                        MissingVariableContent,
                        contentPosition.width)
                    : 0f;
                EditorUiProperty.Layout layout =
                    EditorUiProperty.CalculateLayout(
                        contentPosition,
                        valueHeight,
                        EditorUiProperty.GetLabelWidth(label),
                        missingVariable,
                        GetActionWidth(contentPosition.width),
                        messageHeight,
                        CompositeMinimumControlWidth);
                if (layout.Label.width > 0f)
                {
                    EditorGUI.LabelField(layout.Label, label);
                }

                float modeWidth = Mathf.Min(
                    ModeWidth,
                    Mathf.Max(
                        0f,
                        layout.Control.width * 0.45f));
                Rect modeRect = new Rect(
                    layout.Control.x,
                    layout.Control.y,
                    modeWidth,
                    EditorGUIUtility.singleLineHeight);
                Rect valueRect = new Rect(
                    modeRect.xMax + EditorUiMetrics.InlineSpacing,
                    layout.Control.y,
                    Mathf.Max(
                        0f,
                        layout.Control.width - modeWidth -
                        EditorUiMetrics.InlineSpacing),
                    valueHeight);

                using (EditorUiProperty.AuthoringBusyScope())
                {
                    EditorGUI.PropertyField(
                        modeRect,
                        mode,
                        GUIContent.none);

                    if (mixedMode)
                    {
                        using (new EditorGUI.DisabledScope(true))
                        {
                            bool previousMixedValue =
                                EditorGUI.showMixedValue;
                            EditorGUI.showMixedValue = true;
                            EditorGUI.TextField(
                                valueRect,
                                GUIContent.none,
                                string.Empty);
                            EditorGUI.showMixedValue = previousMixedValue;
                        }
                    }
                    else if (useVariable)
                    {
                        EditorGUI.PropertyField(
                            valueRect,
                            variable,
                            GUIContent.none,
                            true);
                    }
                    else
                    {
                        EditorGUI.PropertyField(
                            valueRect,
                            constant,
                            GUIContent.none,
                            true);
                    }

                    if (missingVariable)
                    {
                        DrawCreateButton(
                            layout.Action,
                            variable,
                            GetResolvedVariableType());
                    }
                }

                if (missingVariable)
                {
                    EditorGUI.HelpBox(
                        layout.Message,
                        MissingVariableContent.text,
                        MessageType.Error);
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
            SerializedProperty mode =
                property.FindPropertyRelative("mode");
            SerializedProperty constant =
                property.FindPropertyRelative("constantValue");
            SerializedProperty variable =
                property.FindPropertyRelative("variable");
            if (mode == null || constant == null || variable == null)
            {
                return EditorUiProperty.GetHelpBoxHeight(
                    SchemaErrorContent,
                    availableWidth);
            }

            bool mixedMode = mode.hasMultipleDifferentValues;
            bool useVariable =
                !mixedMode &&
                mode.enumValueIndex ==
                (int)ScriptableReferenceMode.Variable;
            SerializedProperty value = useVariable ? variable : constant;
            float valueHeight = mixedMode
                ? EditorGUIUtility.singleLineHeight
                : EditorGUI.GetPropertyHeight(value, true);
            bool missingVariable =
                useVariable &&
                !variable.hasMultipleDifferentValues &&
                variable.objectReferenceValue == null;
            float messageHeight = missingVariable
                ? EditorUiProperty.GetHelpBoxHeight(
                    MissingVariableContent,
                    availableWidth)
                : 0f;
            return EditorUiProperty.GetHeight(
                availableWidth,
                valueHeight,
                EditorUiProperty.GetLabelWidth(label),
                missingVariable,
                GetActionWidth(availableWidth),
                messageHeight,
                CompositeMinimumControlWidth);
        }

        private static float GetActionWidth(float availableWidth)
        {
            return availableWidth <
                EditorUiMetrics.PropertyInlineMinimumWidth
                    ? availableWidth
                    : CreateButtonWidth;
        }

        private static void DrawCreateButton(
            Rect position,
            SerializedProperty variable,
            Type variableType)
        {
            bool canCreate =
                ScriptableAssetCreationUtility.CanMutate(variable);
            bool cacheReady =
                ScriptableAssetCreationUtility.TryHasCreatableType(
                    variableType,
                    out bool hasCreatableType);
            using (new EditorGUI.DisabledScope(
                       !canCreate ||
                       !cacheReady ||
                       !hasCreatableType))
            {
                if (GUI.Button(
                        position,
                        CreateContent,
                        EditorStyles.miniButton))
                {
                    ScriptableAssetCreationUtility.ShowCreateWorkflow(
                        variable,
                        variableType);
                }
            }
        }

        private Type GetResolvedVariableType()
        {
            if (Equals(_resolvedField, fieldInfo))
            {
                return _resolvedVariableType;
            }

            _resolvedField = fieldInfo;
            Type referenceType =
                ScriptableAssetCreationUtility.ResolveFieldAssetType(
                    fieldInfo);
            _resolvedVariableType =
                ScriptableAssetCreationUtility.ResolveReferenceVariableType(
                    referenceType);
            return _resolvedVariableType;
        }
    }
}
