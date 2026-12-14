using System;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Inspector.Editor
{
    /// <summary>
    /// Shared evaluation of the conditional attributes. An unknown member leaves the field visible and editable and
    /// names the problem in its tooltip, so a typo can never hide data.
    /// </summary>
    internal abstract class ConditionalDrawer : PropertyDrawer
    {
        protected bool TryEvaluate(SerializedProperty property, out bool holds)
        {
            ConditionalAttribute condition = (ConditionalAttribute)attribute;
            holds = false;
            if (!InspectorMembers.TryGetOwner(property, out object owner) ||
                !InspectorMembers.TryRead(owner, condition.Member, out object value))
            {
                return false;
            }

            holds = Matches(value, condition.Expected);
            return true;
        }

        internal static bool Matches(object value, object expected)
        {
            if (value == null)
            {
                return expected is bool flag && !flag;
            }

            if (expected is bool wanted && !(value is bool))
            {
                bool assigned = value is UnityEngine.Object reference ? reference != null : true;
                return assigned == wanted;
            }

            return value.Equals(expected) ||
                value is Enum && expected is IConvertible && Convert.ToInt64(value) == Convert.ToInt64(expected);
        }

        protected void DrawField(Rect position, SerializedProperty property, GUIContent label, bool enabled, bool known)
        {
            if (!known)
            {
                label = new GUIContent(label.text + " (?)",
                    "Unknown condition member '" + ((ConditionalAttribute)attribute).Member + "'.");
            }

            using (new EditorGUI.DisabledScope(!enabled))
            {
                EditorGUI.PropertyField(position, property, label, true);
            }
        }
    }

    internal abstract class VisibilityDrawer : ConditionalDrawer
    {
        protected abstract bool VisibleWhenHolds { get; }

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            return IsVisible(property, out _)
                ? EditorGUI.GetPropertyHeight(property, label, true)
                : -EditorGUIUtility.standardVerticalSpacing;
        }

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            if (IsVisible(property, out bool known))
            {
                DrawField(position, property, label, true, known);
            }
        }

        private bool IsVisible(SerializedProperty property, out bool known)
        {
            known = TryEvaluate(property, out bool holds);
            return !known || holds == VisibleWhenHolds;
        }
    }

    [CustomPropertyDrawer(typeof(ShowIfAttribute))]
    internal sealed class ShowIfDrawer : VisibilityDrawer
    {
        protected override bool VisibleWhenHolds => true;
    }

    [CustomPropertyDrawer(typeof(HideIfAttribute))]
    internal sealed class HideIfDrawer : VisibilityDrawer
    {
        protected override bool VisibleWhenHolds => false;
    }

    [CustomPropertyDrawer(typeof(EnableIfAttribute))]
    internal sealed class EnableIfDrawer : ConditionalDrawer
    {
        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            return EditorGUI.GetPropertyHeight(property, label, true);
        }

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            bool known = TryEvaluate(property, out bool holds);
            DrawField(position, property, label, !known || holds, known);
        }
    }
}
