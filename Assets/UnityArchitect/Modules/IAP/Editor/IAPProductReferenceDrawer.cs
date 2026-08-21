using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.IAP.Editor
{
    [CustomPropertyDrawer(typeof(IAPProductReference))]
    public sealed class IAPProductReferenceDrawer : PropertyDrawer
    {
        public override void OnGUI(
            Rect position,
            SerializedProperty property,
            GUIContent label)
        {
            SerializedProperty productId =
                property.FindPropertyRelative("productId");

            if (productId == null)
            {
                EditorGUI.HelpBox(
                    position,
                    "IAPProductReference has no serialized product ID.",
                    MessageType.Error);
                return;
            }

            EditorGUI.PropertyField(position, productId, label, true);
        }

        public override float GetPropertyHeight(
            SerializedProperty property,
            GUIContent label)
        {
            SerializedProperty productId =
                property.FindPropertyRelative("productId");

            return productId == null
                ? EditorGUIUtility.singleLineHeight * 2f
                : EditorGUI.GetPropertyHeight(productId, label, true);
        }
    }
}
