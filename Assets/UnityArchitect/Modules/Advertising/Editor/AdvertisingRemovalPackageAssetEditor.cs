using System;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Advertising.Editor
{
    [CustomEditor(typeof(AdvertisingRemovalPackageAsset))]
    public sealed class AdvertisingRemovalPackageAssetEditor :
        UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            EditorGUILayout.HelpBox(
                "The entitlement is granted by project fulfillment. Owning " +
                "it suppresses exactly the removable placements listed here.",
                MessageType.Info);

            using (new EditorGUI.DisabledScope(
                       EditorApplication.isPlayingOrWillChangePlaymode))
            {
                DrawPropertiesExcluding(serializedObject, "m_Script");
            }

            serializedObject.ApplyModifiedProperties();
            EditorGUILayout.Space(6f);

            if (GUILayout.Button("Validate Package", GUILayout.Height(28f)))
            {
                try
                {
                    ((AdvertisingRemovalPackageAsset)target).Validate();
                    EditorUtility.DisplayDialog(
                        "Remove Ads Package Validation",
                        "Package configuration is valid.",
                        "OK");
                }
                catch (Exception exception)
                {
                    EditorUtility.DisplayDialog(
                        "Remove Ads Package Validation",
                        exception.Message,
                        "OK");
                }
            }
        }
    }
}
