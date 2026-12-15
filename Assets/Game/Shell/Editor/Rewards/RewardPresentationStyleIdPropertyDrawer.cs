using System;
using System.Linq;
using System.Reflection;
using Game.Rewards;
using UnityEditor;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>
    /// Picks a reward presentation style. Lists every <see cref="IRewardPresentationStyle"/> type that declares a
    /// <c>public const string StyleId</c>, such as <see cref="FlyRewardPresentationStyle"/>.
    /// </summary>
    [CustomPropertyDrawer(typeof(RewardPresentationStyleIdAttribute))]
    internal sealed class RewardPresentationStyleIdPropertyDrawer : PropertyDrawer
    {
        private static string[] _cached;

        internal static string[] Styles => _cached ?? (_cached = TypeCache
            .GetTypesDerivedFrom<IRewardPresentationStyle>()
            .Select(type => type.GetField("StyleId", BindingFlags.Public | BindingFlags.Static)?.GetRawConstantValue()
                as string)
            .Where(id => !string.IsNullOrEmpty(id))
            .Distinct()
            .OrderBy(id => id, StringComparer.Ordinal)
            .ToArray());

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            if (property.propertyType != SerializedPropertyType.String)
            {
                EditorGUI.LabelField(position, label.text, "RewardPresentationStyleId needs a string.");
                return;
            }

            string[] ids = Styles;
            string current = property.stringValue;
            int selected = Array.IndexOf(ids, current);
            GUIContent[] options = ids.Select(id => new GUIContent(id)).ToArray();
            // A stored id no style declares stays selected and is marked, never silently replaced.
            if (selected < 0)
            {
                string shown = string.IsNullOrEmpty(current) ? "<none>" : current + " (no such style)";
                options = new[] { new GUIContent(shown) }.Concat(options).ToArray();
            }

            EditorGUI.BeginChangeCheck();
            int next = EditorGUI.Popup(position, label, Mathf.Max(0, selected), options);
            if (EditorGUI.EndChangeCheck())
            {
                int index = selected < 0 ? next - 1 : next;
                if (index >= 0)
                {
                    property.stringValue = ids[index];
                }
            }
        }
    }
}
