using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;
using UnityArchitect.Systems.Save;

namespace UnityArchitect.Platforms.Unity.Save.Editor
{
    [CustomPropertyDrawer(typeof(SaveKeyAttribute))]
    public sealed class SaveKeyPropertyDrawer : PropertyDrawer
    {
        private const string RenameControlNamePrefix =
            "UnityArchitect.Save.SaveKeyRename.";

        private readonly struct RenameStateKey : IEquatable<RenameStateKey>
        {
            public RenameStateKey(int instanceId, string propertyPath)
            {
                InstanceId = instanceId;
                PropertyPath = propertyPath;
            }

            public int InstanceId { get; }
            public string PropertyPath { get; }

            public bool Equals(RenameStateKey other)
            {
                return InstanceId == other.InstanceId &&
                       string.Equals(
                           PropertyPath,
                           other.PropertyPath,
                           StringComparison.Ordinal);
            }

            public override bool Equals(object value)
            {
                return value is RenameStateKey other && Equals(other);
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    return (InstanceId * 397) ^
                           (PropertyPath?.GetHashCode() ?? 0);
                }
            }
        }

        private sealed class RenameState
        {
            public RenameState(
                string original,
                string controlName)
            {
                Original = original;
                Draft = original;
                ControlName = controlName;
                IsFocusPending = true;
            }

            public string Original { get; }
            public string Draft { get; set; }
            public string ControlName { get; }
            public bool IsFocusPending { get; set; }
        }

        private static readonly Dictionary<RenameStateKey, RenameState>
            RenameStates =
                new Dictionary<RenameStateKey, RenameState>();
        private static readonly GUIContent GenerateContent = new GUIContent(
            "Generate",
            "Generate a stable save key from the target asset name.");
        private static readonly GUIContent RenameContent = new GUIContent(
            "Rename",
            "Unlock this save key as a draft. The value changes only after Save.");
        private static readonly GUIContent SaveContent = new GUIContent(
            "Save",
            "Commit the renamed save key.");
        private static readonly GUIContent CancelContent = new GUIContent(
            "Cancel",
            "Discard the rename draft.");
        private static readonly GUIContent SchemaErrorContent = new GUIContent(
            "SaveKey can only be used on a string field.");
        private static readonly GUIContent EmptyKeyContent = new GUIContent(
            "Save key cannot be empty.");
        private static readonly GUIContent WhitespaceContent = new GUIContent(
            "Save key cannot contain leading or trailing whitespace.");
        private static readonly GUIContent InvalidCharacterContent =
            new GUIContent(
                "Use only letters, numbers, hyphens, and underscores.");

        static SaveKeyPropertyDrawer()
        {
            Selection.selectionChanged += ClearRenameStates;
            Undo.undoRedoPerformed += ClearRenameStates;
            EditorApplication.playModeStateChanged += _ => ClearRenameStates();
            AssemblyReloadEvents.beforeAssemblyReload += ClearRenameStates;
        }

        public override void OnGUI(
            Rect position,
            SerializedProperty property,
            GUIContent label)
        {
            EditorGUI.BeginProperty(position, label, property);
            if (property.propertyType != SerializedPropertyType.String)
            {
                using (var contentScope =
                       new EditorUiProperty.ContentScope(position))
                {
                    EditorGUI.HelpBox(
                        contentScope.Position,
                        SchemaErrorContent.text,
                        MessageType.Error);
                }
                EditorGUI.EndProperty();
                return;
            }

            using (var contentScope =
                   new EditorUiProperty.ContentScope(position))
            {
            RenameStateKey stateKey = GetStateKey(property);
            RenameState state = GetCurrentState(property, stateKey, true);
            if (state != null &&
                state.IsFocusPending &&
                Event.current.rawType == EventType.MouseDown)
            {
                state.IsFocusPending = false;
            }
            string candidate = state == null
                ? property.stringValue
                : state.Draft;
            GUIContent validationContent = GetValidationContent(candidate);
            bool showValidation = state != null
                ? validationContent != null
                : !property.hasMultipleDifferentValues &&
                  !string.IsNullOrWhiteSpace(property.stringValue) &&
                  validationContent != null;
            float line = EditorGUIUtility.singleLineHeight;
            float messageHeight = showValidation
                ? EditorUiProperty.GetHelpBoxHeight(
                    validationContent,
                    contentScope.Position.width)
                : 0f;
            GUIContent actionContent = state == null
                ? string.IsNullOrWhiteSpace(property.stringValue)
                    ? GenerateContent
                    : RenameContent
                : SaveContent;
            float actionWidth = GetActionWidth(state != null, actionContent);
            EditorUiProperty.Layout layout =
                EditorUiProperty.CalculateLayout(
                    contentScope.Position,
                    line,
                    EditorUiProperty.GetLabelWidth(label),
                    true,
                    actionWidth,
                    messageHeight);

            if (layout.Label.width > 0f)
            {
                EditorGUI.LabelField(layout.Label, label);
            }
            bool editorBusy = EditorApplication.isCompiling ||
                              EditorApplication.isUpdating;
            if (state == null)
            {
                DrawReadOnlyMode(
                    layout,
                    property,
                    stateKey,
                    actionContent,
                    editorBusy);
            }
            else
            {
                DrawRenameMode(
                    layout,
                    property,
                    stateKey,
                    state,
                    editorBusy);
            }

            if (showValidation)
            {
                EditorGUI.HelpBox(
                    layout.Message,
                    validationContent.text,
                    MessageType.Warning);
            }
            }

            EditorGUI.EndProperty();
        }

        public override float GetPropertyHeight(
            SerializedProperty property,
            GUIContent label)
        {
            if (property.propertyType != SerializedPropertyType.String)
            {
                return EditorUiProperty.GetHelpBoxHeight(
                    SchemaErrorContent,
                    EditorUiProperty.GetCurrentContentWidth());
            }

            RenameState state = GetCurrentState(
                property,
                GetStateKey(property),
                false);
            string candidate = state == null
                ? property.stringValue
                : state.Draft;
            GUIContent validationContent = GetValidationContent(candidate);
            bool showValidation = state != null
                ? validationContent != null
                : !property.hasMultipleDifferentValues &&
                  !string.IsNullOrWhiteSpace(property.stringValue) &&
                  validationContent != null;
            GUIContent actionContent = state == null
                ? string.IsNullOrWhiteSpace(property.stringValue)
                    ? GenerateContent
                    : RenameContent
                : SaveContent;
            float line = EditorGUIUtility.singleLineHeight;
            return CalculateHeightForWidth(
                EditorUiProperty.GetCurrentContentWidth(),
                state != null,
                showValidation,
                actionContent,
                EditorUiProperty.GetLabelWidth(label),
                validationContent);
        }

        internal static float GetHeightForWidth(
            float width,
            bool isRenaming,
            bool hasValidation,
            GUIContent actionContent = null)
        {
            return CalculateHeightForWidth(
                width,
                isRenaming,
                hasValidation,
                actionContent,
                EditorGUIUtility.labelWidth,
                hasValidation ? InvalidCharacterContent : null);
        }

        private static float CalculateHeightForWidth(
            float width,
            bool isRenaming,
            bool hasValidation,
            GUIContent actionContent,
            float labelWidth,
            GUIContent validationContent)
        {
            float line = EditorGUIUtility.singleLineHeight;
            GUIContent resolvedAction = actionContent ??
                (isRenaming ? SaveContent : RenameContent);
            return EditorUiProperty.GetHeight(
                width,
                line,
                labelWidth,
                true,
                GetActionWidth(isRenaming, resolvedAction),
                hasValidation
                    ? EditorUiProperty.GetHelpBoxHeight(
                        validationContent,
                        width)
                    : 0f);
        }

        private static void DrawReadOnlyMode(
            EditorUiProperty.Layout layout,
            SerializedProperty property,
            RenameStateKey stateKey,
            GUIContent actionContent,
            bool editorBusy)
        {
            bool previousMixed = EditorGUI.showMixedValue;
            EditorGUI.showMixedValue = property.hasMultipleDifferentValues;
            using (new EditorGUI.DisabledScope(true))
            {
                EditorGUI.TextField(
                    layout.Control,
                    property.hasMultipleDifferentValues
                        ? string.Empty
                        : property.stringValue ?? string.Empty);
            }
            EditorGUI.showMixedValue = previousMixed;

            bool singleTarget =
                !property.hasMultipleDifferentValues &&
                property.serializedObject.targetObjects.Length == 1;
            using (EditorUiProperty.AuthoringBusyScope(
                       editorBusy || !singleTarget))
            {
                if (!GUI.Button(
                        layout.Action,
                        actionContent,
                        EditorStyles.miniButton))
                {
                    return;
                }

                if (string.IsNullOrWhiteSpace(property.stringValue))
                {
                    Generate(property);
                }
                else
                {
                    RenameStates[stateKey] =
                        new RenameState(
                            property.stringValue,
                            GetRenameControlName(
                                stateKey.InstanceId,
                                stateKey.PropertyPath));
                    GUI.FocusControl(null);
                    InternalEditorUtility.RepaintAllViews();
                }
            }
        }

        private static void DrawRenameMode(
            EditorUiProperty.Layout layout,
            SerializedProperty property,
            RenameStateKey stateKey,
            RenameState state,
            bool editorBusy)
        {
            Rect saveRect;
            Rect cancelRect;
            SplitActions(layout.Action, out saveRect, out cancelRect);

            GUI.SetNextControlName(state.ControlName);
            state.Draft = EditorGUI.TextField(
                layout.Control,
                state.Draft ?? string.Empty);
            if (state.IsFocusPending &&
                Event.current.type == EventType.Repaint)
            {
                EditorGUI.FocusTextInControl(state.ControlName);
                state.IsFocusPending = false;
                InternalEditorUtility.RepaintAllViews();
            }

            string currentError = GetValidationError(state.Draft);
            using (EditorUiProperty.AuthoringBusyScope(editorBusy))
            {
                using (new EditorGUI.DisabledScope(
                           !string.IsNullOrEmpty(currentError)))
                {
                    if (GUI.Button(
                            saveRect,
                            SaveContent,
                            EditorStyles.miniButton))
                    {
                        SaveKeyValidator.Validate(state.Draft);
                        EditorUiProperty.ApplyStringToTargets(
                            property.serializedObject.targetObjects,
                            property.propertyPath,
                            state.Draft,
                            "Rename Save Key");
                        RenameStates.Remove(stateKey);
                        GUI.FocusControl(null);
                        InternalEditorUtility.RepaintAllViews();
                    }
                }
            }

            if (GUI.Button(
                    cancelRect,
                    CancelContent,
                    EditorStyles.miniButton))
            {
                RenameStates.Remove(stateKey);
                GUI.FocusControl(null);
                InternalEditorUtility.RepaintAllViews();
            }
        }

        private static void Generate(SerializedProperty property)
        {
            UnityEngine.Object target =
                property.serializedObject.targetObject;
            string key = SaveKeyGenerator.Generate(target.name);
            SaveKeyValidator.Validate(key);
            EditorUiProperty.ApplyStringToTargets(
                property.serializedObject.targetObjects,
                property.propertyPath,
                key,
                "Generate Save Key");
            GUI.FocusControl(null);
            InternalEditorUtility.RepaintAllViews();
        }

        private static float GetActionWidth(
            bool isRenaming,
            GUIContent actionContent)
        {
            float primary = EditorUiLayout.MeasureButtonWidth(
                actionContent,
                EditorStyles.miniButton);
            if (!isRenaming)
            {
                return primary;
            }

            float secondary = EditorUiLayout.MeasureButtonWidth(
                CancelContent,
                EditorStyles.miniButton);
            return Mathf.Max(primary, secondary) * 2f +
                   EditorUiMetrics.InnerSpacing;
        }

        private static void SplitActions(
            Rect action,
            out Rect save,
            out Rect cancel)
        {
            float spacing = Mathf.Min(
                EditorUiMetrics.InnerSpacing,
                action.width);
            float available = Mathf.Max(0f, action.width - spacing);
            float saveWidth = available * 0.5f;
            save = new Rect(
                action.x,
                action.y,
                saveWidth,
                action.height);
            cancel = new Rect(
                save.xMax + spacing,
                action.y,
                Mathf.Max(0f, action.xMax - save.xMax - spacing),
                action.height);
        }

        private static RenameStateKey GetStateKey(
            SerializedProperty property)
        {
            return new RenameStateKey(
                property.serializedObject.targetObject.GetInstanceID(),
                property.propertyPath);
        }

        private static string GetRenameControlName(
            int instanceId,
            string propertyPath)
        {
            return RenameControlNamePrefix +
                   instanceId.ToString(CultureInfo.InvariantCulture) + "." +
                   (propertyPath ?? string.Empty);
        }

        private static RenameState GetCurrentState(
            SerializedProperty property,
            RenameStateKey stateKey,
            bool pruneStale)
        {
            if (!IsRenameContextValid(property))
            {
                if (pruneStale)
                {
                    RenameStates.Remove(stateKey);
                }
                return null;
            }

            if (!RenameStates.TryGetValue(stateKey, out RenameState state))
            {
                return null;
            }

            if (string.Equals(
                    state.Original,
                    property.stringValue,
                    StringComparison.Ordinal))
            {
                return state;
            }

            if (pruneStale)
            {
                RenameStates.Remove(stateKey);
            }
            return null;
        }

        internal static bool IsRenameContextValid(
            SerializedProperty property)
        {
            return property != null &&
                   property.serializedObject != null &&
                   !property.serializedObject.isEditingMultipleObjects &&
                   property.serializedObject.targetObjects.Length == 1 &&
                   !property.hasMultipleDifferentValues;
        }

        private static void ClearRenameStates()
        {
            RenameStates.Clear();
        }

        internal static string GetValidationError(string key)
        {
            return GetValidationContent(key)?.text ?? string.Empty;
        }

        private static GUIContent GetValidationContent(string key)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                return EmptyKeyContent;
            }
            if (char.IsWhiteSpace(key[0]) ||
                char.IsWhiteSpace(key[key.Length - 1]))
            {
                return WhitespaceContent;
            }

            for (int index = 0; index < key.Length; index++)
            {
                char character = key[index];
                if (!char.IsLetterOrDigit(character) &&
                    character != '-' &&
                    character != '_')
                {
                    return InvalidCharacterContent;
                }
            }

            return null;
        }
    }
}
