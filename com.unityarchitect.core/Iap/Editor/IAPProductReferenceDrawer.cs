using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.IAP.Editor
{
    [CustomPropertyDrawer(typeof(IAPProductReference))]
    public sealed class IAPProductReferenceDrawer : PropertyDrawer
    {
        private static readonly GUIContent SchemaErrorContent = new GUIContent(
            "IAPProductReference has no serialized product ID.");

        public override void OnGUI(
            Rect position,
            SerializedProperty property,
            GUIContent label)
        {
            EditorGUI.BeginProperty(position, label, property);
            try
            {
                SerializedProperty productId =
                    property.FindPropertyRelative("productId");

                if (productId == null)
                {
                    using (var contentScope =
                           new EditorUiProperty.ContentScope(position))
                    {
                        EditorGUI.HelpBox(
                            contentScope.Position,
                            SchemaErrorContent.text,
                            MessageType.Error);
                    }
                    return;
                }

                using (EditorUiProperty.AuthoringBusyScope())
                {
                    EditorGUI.PropertyField(
                        position,
                        productId,
                        label,
                        true);
                }
            }
            finally
            {
                EditorGUI.EndProperty();
            }
        }

        public override float GetPropertyHeight(
            SerializedProperty property,
            GUIContent label)
        {
            SerializedProperty productId =
                property.FindPropertyRelative("productId");

            return productId == null
                ? EditorUiProperty.GetHelpBoxHeight(
                    SchemaErrorContent,
                    EditorUiProperty.GetCurrentContentWidth())
                : EditorGUI.GetPropertyHeight(productId, label, true);
        }
    }
}
