using System.IO;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.IAP.Editor
{
    [CustomEditor(typeof(IAPConfiguration))]
    internal sealed class IAPConfigurationEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            EditorGUILayout.Space(EditorUiMetrics.InnerSpacing);

            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.FlexibleSpace();
                if (EditorUiLayout.PrimaryButton("Open IAP Manager", 128f))
                {
                    IAPManagerWindow.Open((IAPConfiguration)target);
                }
            }
        }
    }
}
