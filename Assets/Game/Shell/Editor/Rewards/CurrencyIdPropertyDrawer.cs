using System;
using System.Linq;
using Game.Rewards;
using UnityEditor;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>Picks a currency from the Rewards config the project runs with (the game's copy when it has one).</summary>
    [CustomPropertyDrawer(typeof(CurrencyIdAttribute))]
    internal sealed class CurrencyIdPropertyDrawer : PropertyDrawer
    {
        private static string[] _cached;

        static CurrencyIdPropertyDrawer()
        {
            EditorApplication.projectChanged += () => _cached = null;
        }

        internal static string[] Currencies =>
            _cached ?? (_cached = GameConfigsInUse.Find<RewardsConfig>()?.CurrencyIds
                .Where(id => !string.IsNullOrEmpty(id)).ToArray() ?? Array.Empty<string>());

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            if (property.propertyType != SerializedPropertyType.String)
            {
                EditorGUI.LabelField(position, label.text, "CurrencyId needs a string.");
                return;
            }

            using (new EditorGUI.PropertyScope(position, label, property))
            {
                string[] ids = Currencies;
                string current = property.stringValue;
                int selected = Array.IndexOf(ids, current);
                GUIContent[] options = ids.Select(id => new GUIContent(id)).ToArray();
                // A stored id the config no longer lists stays selected and is marked, never silently replaced.
                if (selected < 0)
                {
                    string shown = string.IsNullOrEmpty(current) ? "<none>" : current + " (not in Rewards Config)";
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
}
