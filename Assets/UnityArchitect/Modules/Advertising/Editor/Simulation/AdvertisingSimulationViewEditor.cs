using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using UnityArchitect.Platforms.Unity.EditorUi;
using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising.Editor
{
    [CustomEditor(typeof(AdvertisingSimulationView))]
    internal sealed class AdvertisingSimulationViewEditor : UnityEditor.Editor
    {
        private static readonly Dictionary<string, AdvertisingFormatAttribute>
            FormatMetadata = BuildFormatMetadata();

        private SerializedProperty _previewLabel;
        private SerializedProperty _accentColor;
        private SerializedProperty _viewTemplate;

        private void OnEnable()
        {
            _previewLabel = serializedObject.FindProperty("previewLabel");
            _accentColor = serializedObject.FindProperty("accentColor");
            _viewTemplate = serializedObject.FindProperty("viewTemplate");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            var view = (AdvertisingSimulationView)target;
            bool resolved = TryResolveFormat(view, out string formatKey);
            bool formatDeclared = resolved &&
                                  TryGetFormatMetadata(formatKey, out _);

            using (new EditorGUI.DisabledScope(true))
            {
                EditorGUILayout.TextField("Format Key", resolved ? formatKey : "Unknown");
            }

            EditorGUILayout.PropertyField(_previewLabel, new GUIContent(
                "Preview Label",
                "Cosmetic text shown by the Editor simulator. It does not change the Format Key or provider routing."));
            EditorGUILayout.PropertyField(_accentColor);

            using (new EditorGUI.DisabledScope(true))
            {
                EditorGUILayout.PropertyField(_viewTemplate, new GUIContent("View Template"));
            }

            if (_viewTemplate.objectReferenceValue == null)
            {
                EditorGUILayout.HelpBox(
                    "View Template is missing. Reimport or repair the Advertising package.",
                    MessageType.Error);
            }

            if (string.IsNullOrWhiteSpace(_previewLabel.stringValue))
            {
                EditorGUILayout.HelpBox(
                    "Preview Label is empty. The simulator will display 'Advertisement'.",
                    MessageType.Warning);
            }

            if (!resolved)
            {
                EditorGUILayout.HelpBox(
                    "Simulator prefab names must follow 'AdvertisingSimulation{Format}', for example 'AdvertisingSimulationRewardedInterstitial'.",
                    MessageType.Error);
            }
            else if (!formatDeclared)
            {
                EditorGUILayout.HelpBox(
                    $"No installed Advertising ad type declares format '{formatKey}'. Import the owning provider before previewing this format.",
                    MessageType.Error);
            }
            else
            {
                EditorGUILayout.HelpBox(
                    "Preview Label and Accent Color are visual-only. Format Key remains the source of behavior and provider routing.",
                    MessageType.Info);
            }

            bool changed = serializedObject.ApplyModifiedProperties();

            float actionWidth = 0f;
            actionWidth = EditorUiLayout.AccumulateButtonGroupWidth(
                actionWidth,
                "Open Layout in UI Builder",
                EditorUiStyles.CompactButton,
                176f);
            actionWidth = EditorUiLayout.AccumulateButtonGroupWidth(
                actionWidth,
                "Open Live Ad Preview",
                EditorUiStyles.PrimaryButton);

            using (new EditorGUI.DisabledScope(_viewTemplate.objectReferenceValue == null || targets.Length != 1))
            {
                if (EditorUiLayout.CompactButton("Open Layout in UI Builder", actionWidth))
                {
                    AssetDatabase.OpenAsset(_viewTemplate.objectReferenceValue);
                }
            }

            using (new EditorGUI.DisabledScope(
                       !formatDeclared ||
                       _viewTemplate.objectReferenceValue == null ||
                       targets.Length != 1))
            {
                if (EditorUiLayout.PrimaryButton("Open Live Ad Preview", actionWidth))
                {
                    AdvertisingSimulationPreviewWindow.Open(view, formatKey);
                }
            }

            if (changed)
            {
                AdvertisingSimulationPreviewWindow.RefreshIfShowing(view);
            }
        }

        internal static bool TryResolveFormat(AdvertisingSimulationView view, out string formatKey)
        {
            string prefabName = view == null ? string.Empty : view.gameObject.name;
            return AdvertisingEditorSimulationPresenter.TryResolveFormatKey(prefabName, out formatKey);
        }

        internal static bool TryGetFormatMetadata(string formatKey, out AdvertisingFormatAttribute format)
        {
            if (string.IsNullOrWhiteSpace(formatKey) ||
                !FormatMetadata.TryGetValue(formatKey, out format) ||
                format == null)
            {
                format = null;
                return false;
            }

            return true;
        }

        private static Dictionary<string, AdvertisingFormatAttribute>
            BuildFormatMetadata()
        {
            var formats =
                new Dictionary<string, AdvertisingFormatAttribute>(StringComparer.Ordinal);
            var types = new List<Type>();

            foreach (Type type in TypeCache.GetTypesDerivedFrom<
                         AdvertisingPlacementAsset>())
            {
                types.Add(type);
            }

            types.Sort((left, right) => string.Compare( left.FullName, right.FullName, StringComparison.Ordinal));

            for (int index = 0; index < types.Count; index++)
            {
                AdvertisingFormatAttribute format =
                    AdvertisingAdMetadata.GetFormat(types[index]);

                if (format == null)
                {
                    continue;
                }

                if (formats.TryGetValue(
                        format.Key,
                        out AdvertisingFormatAttribute existing) &&
                    (existing.Behavior != format.Behavior ||
                     !string.Equals(
                         existing.DisplayName,
                         format.DisplayName,
                         StringComparison.Ordinal)))
                {
                    formats[format.Key] = null;
                    continue;
                }

                if (!formats.ContainsKey(format.Key))
                {
                    formats.Add(format.Key, format);
                }
            }

            return formats;
        }
    }
}
