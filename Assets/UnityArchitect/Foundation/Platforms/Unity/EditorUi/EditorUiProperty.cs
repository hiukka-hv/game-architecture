using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.EditorUi
{
    /// <summary>Layout, selector and authoring helpers for serialized property drawers.</summary>
    public static class EditorUiProperty
    {
        /// <summary>Visual state of a selector button.</summary>
        public enum SelectorState
        {
            Normal,
            Empty,
            Loading,
            Missing,
            Ambiguous,
            Error,
            Mixed
        }

        /// <summary>Indents a rectangle once and resets the indent level until disposed.</summary>
        public readonly struct ContentScope : IDisposable
        {
            private readonly int _previousIndent;

            public ContentScope(Rect position)
            {
                _previousIndent = EditorGUI.indentLevel;
                Position = EditorGUI.IndentedRect(position);
                EditorGUI.indentLevel = 0;
            }

            public Rect Position { get; }

            public void Dispose()
            {
                EditorGUI.indentLevel = _previousIndent;
            }
        }

        /// <summary>Rectangles of one property row; IsStacked is true when the row wraps onto several lines.</summary>
        public readonly struct Layout
        {
            public Layout(Rect bounds, Rect label, Rect control, Rect action, Rect message, bool isStacked)
            {
                Bounds = bounds;
                Label = label;
                Control = control;
                Action = action;
                Message = message;
                IsStacked = isStacked;
            }

            public Rect Bounds { get; }

            public Rect Label { get; }

            public Rect Control { get; }

            public Rect Action { get; }

            public Rect Message { get; }

            public bool IsStacked { get; }

            public float Height => Bounds.height;
        }

        public static Layout CalculateLayout(
            Rect position,
            float lineHeight,
            float labelWidth,
            bool hasAction,
            float actionWidth,
            float messageHeight = 0f,
            float minimumControlWidth =
                EditorUiMetrics.PropertyMinimumControlWidth)
        {
            float width = Mathf.Max(0f, position.width);
            float resolvedLineHeight = Mathf.Max(0f, lineHeight);
            float resolvedMessageHeight = Mathf.Max(0f, messageHeight);
            float resolvedActionWidth = hasAction
                ? Mathf.Clamp(actionWidth, 0f, width)
                : 0f;
            bool hasLabel = labelWidth > 0f;
            float resolvedLabelWidth = hasLabel
                ? Mathf.Clamp(
                    labelWidth,
                    Mathf.Min(EditorUiMetrics.PropertyMinimumLabelWidth, width),
                    Mathf.Min(
                        EditorUiMetrics.PropertyMaximumLabelWidth,
                        width))
                : 0f;
            bool canDrawInline =
                width >= EditorUiMetrics.PropertyInlineMinimumWidth &&
                width - resolvedLabelWidth - resolvedActionWidth -
                (hasLabel ? EditorUiMetrics.InlineSpacing : 0f) -
                (hasAction ? EditorUiMetrics.InlineSpacing : 0f) >= Mathf.Max(0f, minimumControlWidth);

            Rect label = new Rect(position.x, position.y, 0f, 0f);
            Rect control = new Rect(position.x, position.y, width, resolvedLineHeight);
            Rect action = new Rect(position.xMax, position.y, 0f, 0f);
            float contentBottom = canDrawInline
                ? PlaceInline(position, resolvedLineHeight, hasLabel, resolvedLabelWidth, hasAction,
                    resolvedActionWidth, ref label, ref control, ref action)
                : PlaceStacked(position, width, resolvedLineHeight, hasLabel, hasAction, resolvedActionWidth,
                    minimumControlWidth, ref label, ref control, ref action);

            Rect message = new Rect(position.x, contentBottom, width, 0f);
            if (resolvedMessageHeight > 0f)
            {
                message.y += EditorUiMetrics.InlineSpacing;
                message.height = resolvedMessageHeight;
                contentBottom = message.yMax;
            }

            Rect bounds = new Rect(position.x, position.y, width, Mathf.Max(0f, contentBottom - position.y));
            return new Layout(bounds, label, control, action, message, !canDrawInline);
        }

        private static float PlaceInline(
            Rect position,
            float resolvedLineHeight,
            bool hasLabel,
            float resolvedLabelWidth,
            bool hasAction,
            float resolvedActionWidth,
            ref Rect label,
            ref Rect control,
            ref Rect action)
        {
            float cursor = position.x;
            if (hasLabel)
            {
                label = new Rect(cursor, position.y, resolvedLabelWidth, resolvedLineHeight);
                cursor = label.xMax + EditorUiMetrics.InlineSpacing;
            }

            float actionSpacing = hasAction
                ? EditorUiMetrics.InlineSpacing
                : 0f;
            float controlWidth = Mathf.Max(0f, position.xMax - cursor - resolvedActionWidth - actionSpacing);
            control = new Rect(cursor, position.y, controlWidth, resolvedLineHeight);

            if (hasAction)
            {
                action = new Rect(
                    control.xMax + actionSpacing,
                    position.y,
                    resolvedActionWidth,
                    resolvedLineHeight);
            }

            return position.y + resolvedLineHeight;
        }

        private static float PlaceStacked(
            Rect position,
            float width,
            float resolvedLineHeight,
            bool hasLabel,
            bool hasAction,
            float resolvedActionWidth,
            float minimumControlWidth,
            ref Rect label,
            ref Rect control,
            ref Rect action)
        {
            float cursorY = position.y;
            if (hasLabel)
            {
                label = new Rect(position.x, cursorY, width, resolvedLineHeight);
                cursorY += resolvedLineHeight +
                           EditorUiMetrics.InlineSpacing;
            }

            bool actionFitsBesideControl =
                !hasAction ||
                width - resolvedActionWidth -
                EditorUiMetrics.InlineSpacing >=
                Mathf.Max(0f, minimumControlWidth);
            if (actionFitsBesideControl)
            {
                float actionSpacing = hasAction
                    ? EditorUiMetrics.InlineSpacing
                    : 0f;
                control = new Rect(
                    position.x,
                    cursorY,
                    Mathf.Max(0f, width - resolvedActionWidth - actionSpacing),
                    resolvedLineHeight);
                if (hasAction)
                {
                    action = new Rect(
                        control.xMax + actionSpacing,
                        cursorY,
                        resolvedActionWidth,
                        resolvedLineHeight);
                }

                return cursorY + resolvedLineHeight;
            }
            else
            {
                control = new Rect(position.x, cursorY, width, resolvedLineHeight);
                cursorY += resolvedLineHeight +
                           EditorUiMetrics.InlineSpacing;
                action = new Rect(position.x, cursorY, width, resolvedLineHeight);
                return cursorY + resolvedLineHeight;
            }
        }

        public static float GetHeight(
            float width,
            float lineHeight,
            float labelWidth,
            bool hasAction,
            float actionWidth,
            float messageHeight = 0f,
            float minimumControlWidth =
                EditorUiMetrics.PropertyMinimumControlWidth)
        {
            return CalculateLayout(
                new Rect(0f, 0f, width, 0f),
                lineHeight,
                labelWidth,
                hasAction,
                actionWidth,
                messageHeight,
                minimumControlWidth).Height;
        }

        public static float GetLabelWidth(GUIContent label)
        {
            return label == null ||
                   string.IsNullOrEmpty(label.text) && label.image == null
                ? 0f
                : EditorGUIUtility.labelWidth;
        }

        public static float GetCurrentContentWidth()
        {
            return Mathf.Max(
                0f,
                EditorGUIUtility.currentViewWidth -
                EditorUiMetrics.InspectorHorizontalMargin -
                EditorGUI.indentLevel *
                EditorUiMetrics.InspectorIndentWidth);
        }

        public static float GetHelpBoxHeight(GUIContent content, float width, float minimumLines = 2f)
        {
            float lineHeight = EditorGUIUtility.singleLineHeight;
            return Mathf.Max(
                lineHeight * Mathf.Max(1f, minimumLines),
                EditorStyles.helpBox.CalcHeight(
                    content ?? GUIContent.none,
                    Mathf.Max(1f, width)));
        }

        public static GUIContent UpdateContent(
            GUIContent content,
            string text,
            string tooltip = null,
            Texture image = null)
        {
            GUIContent target = content ?? new GUIContent();
            target.text = text ?? string.Empty;
            target.tooltip = tooltip ?? string.Empty;
            target.image = image;
            return target;
        }

        public static GUIContent UpdateSelectorContent(
            GUIContent content,
            string value,
            string emptyLabel,
            SelectorState state,
            string tooltip = null)
        {
            string display = state switch
            {
                SelectorState.Mixed => "—",
                SelectorState.Loading => string.IsNullOrWhiteSpace(value)
                    ? "Loading…"
                    : value,
                SelectorState.Empty => string.IsNullOrWhiteSpace(emptyLabel)
                    ? "None"
                    : emptyLabel,
                _ => string.IsNullOrWhiteSpace(value)
                    ? string.IsNullOrWhiteSpace(emptyLabel) ? "None" : emptyLabel
                    : value
            };
            return UpdateContent(content, display, tooltip);
        }

        public static bool DrawSelector(Rect position, GUIContent content, SelectorState state, bool isEnabled = true)
        {
            bool previousMixedValue = EditorGUI.showMixedValue;
            Color previousBackgroundColor = GUI.backgroundColor;
            try
            {
                EditorGUI.showMixedValue = state == SelectorState.Mixed;
                if (state == SelectorState.Missing || state == SelectorState.Error)
                {
                    GUI.backgroundColor = new Color(1f, 0.62f, 0.62f, 1f);
                }
                else if (state == SelectorState.Ambiguous)
                {
                    GUI.backgroundColor = new Color(1f, 0.78f, 0.38f, 1f);
                }

                using (new EditorGUI.DisabledScope(!isEnabled))
                {
                    return GUI.Button(position, content ?? GUIContent.none, EditorStyles.popup);
                }
            }
            finally
            {
                GUI.backgroundColor = previousBackgroundColor;
                EditorGUI.showMixedValue = previousMixedValue;
            }
        }

        /// <summary>
        /// Gets whether authoring edits must wait: during Play Mode changes, compilation or asset import.
        /// </summary>
        public static bool IsAuthoringBusy()
        {
            return EditorApplication.isPlayingOrWillChangePlaymode ||
                   EditorApplication.isCompiling ||
                   EditorApplication.isUpdating;
        }

        public static EditorGUI.DisabledScope AuthoringBusyScope(bool isBusy = false)
        {
            return new EditorGUI.DisabledScope(isBusy || IsAuthoringBusy());
        }

        public static int ApplyStringToTargets(
            UnityEngine.Object[] targets,
            string propertyPath,
            string value,
            string undoName)
        {
            if (targets == null)
            {
                throw new ArgumentNullException(nameof(targets));
            }

            if (string.IsNullOrWhiteSpace(propertyPath))
            {
                throw new ArgumentException("Serialized property path cannot be empty.", nameof(propertyPath));
            }

            if (string.IsNullOrWhiteSpace(undoName))
            {
                throw new ArgumentException("Undo name cannot be empty.", nameof(undoName));
            }

            if (IsAuthoringBusy())
            {
                return 0;
            }

            string resolvedValue = value ?? string.Empty;
            var changedTargets = new List<UnityEngine.Object>(targets.Length);
            // Own every temporary SerializedObject until validation and mutation have finished.
            var ownedObjects = new List<SerializedObject>(targets.Length);
            var changedObjects = new List<SerializedObject>(targets.Length);
            try
            {
                CollectChangedTargets(targets, propertyPath, resolvedValue, changedTargets, ownedObjects, changedObjects);

                if (changedTargets.Count == 0)
                {
                    return 0;
                }

                Undo.RecordObjects(changedTargets.ToArray(), undoName);
                for (int index = 0; index < changedObjects.Count; index++)
                {
                    SerializedObject serializedObject = changedObjects[index];
                    using SerializedProperty property = serializedObject.FindProperty(propertyPath);
                    property.stringValue = resolvedValue;
                    serializedObject.ApplyModifiedProperties();
                    EditorUtility.SetDirty(changedTargets[index]);
                }

                return changedTargets.Count;
            }
            finally
            {
                foreach (SerializedObject ownedObject in ownedObjects)
                {
                    ownedObject.Dispose();
                }
            }
        }

        // Every SerializedObject created here is added to ownedObjects so the caller disposes it.
        private static void CollectChangedTargets(
            UnityEngine.Object[] targets,
            string propertyPath,
            string resolvedValue,
            List<UnityEngine.Object> changedTargets,
            List<SerializedObject> ownedObjects,
            List<SerializedObject> changedObjects)
        {
            for (int index = 0; index < targets.Length; index++)
            {
                UnityEngine.Object target = targets[index];
                if (target == null || changedTargets.Contains(target))
                {
                    continue;
                }

                var serializedObject = new SerializedObject(target);
                ownedObjects.Add(serializedObject);
                serializedObject.UpdateIfRequiredOrScript();
                using SerializedProperty property = serializedObject.FindProperty(propertyPath);
                if (property == null)
                {
                    throw new ArgumentException($"Property '{propertyPath}' was not found on '{target.name}'.", nameof(propertyPath));
                }

                if (property.propertyType != SerializedPropertyType.String)
                {
                    throw new ArgumentException($"Property '{propertyPath}' on '{target.name}' is not a string.", nameof(propertyPath));
                }

                if (string.Equals(property.stringValue, resolvedValue, StringComparison.Ordinal))
                {
                    continue;
                }

                changedTargets.Add(target);
                changedObjects.Add(serializedObject);
            }
        }
    }
}
