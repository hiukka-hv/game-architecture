using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.Audio.Editor
{
    /// <summary>Inspector for the audio host with a shortcut to the Audio Manager window.</summary>
    [CustomEditor(typeof(UnityAudioHost))]
    public sealed class UnityAudioHostEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);

            if (EditorUiLayout.PrimaryButton("Open Audio Manager"))
            {
                AudioManagerWindow.Open();
            }
        }
    }
}
