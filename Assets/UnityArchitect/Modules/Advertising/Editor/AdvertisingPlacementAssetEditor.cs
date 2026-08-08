using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Advertising.Editor
{
    [CustomEditor(typeof(AdvertisingPlacementAsset), true)]
    public sealed class AdvertisingPlacementAssetEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            EditorGUILayout.HelpBox(
                "This asset is the source of truth for one gameplay " +
                "placement. Provider-specific fields belong here; SDK-wide " +
                "consent remains owned by Privacy.",
                MessageType.Info);

            using (new EditorGUI.DisabledScope(
                       EditorApplication.isPlayingOrWillChangePlaymode))
            {
                DrawPropertiesExcluding(serializedObject, "m_Script");
            }

            serializedObject.ApplyModifiedProperties();
            EditorGUILayout.Space(6f);

            if (GUILayout.Button("Validate Placement", GUILayout.Height(28f)))
            {
                ValidatePlacement();
            }
        }

        private void ValidatePlacement()
        {
            var errors = new List<string>();

            for (int index = 0; index < targets.Length; index++)
            {
                try
                {
                    ((AdvertisingPlacementAsset)targets[index]).Validate();
                }
                catch (Exception exception)
                {
                    errors.Add(exception.Message);
                }
            }

            EditorUtility.DisplayDialog(
                "Advertising Placement Validation",
                errors.Count == 0
                    ? "Placement configuration is valid."
                    : string.Join("\n\n", errors),
                "OK");
        }
    }
}
