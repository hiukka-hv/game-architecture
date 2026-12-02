using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.Localization.Editor
{
    [CustomEditor(typeof(UnityLocalizedText))]
    internal sealed class UnityLocalizedTextEditor : UnityEditor.Editor
    {
        private SerializedProperty _target;
        private SerializedProperty _localizationKey;
        private SerializedProperty _fontProfile;
        private string _proposedKey = string.Empty;

        private void OnEnable()
        {
            _target = serializedObject.FindProperty("target");
            _fontProfile = serializedObject.FindProperty("fontProfile");
            _localizationKey =
                serializedObject.FindProperty("localizationKey");
            _proposedKey = BuildSuggestedKey(((UnityLocalizedText)target).transform);
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            using (EditorUiProperty.AuthoringBusyScope())
            {
                EditorGUILayout.PropertyField(_target);
                EditorGUILayout.PropertyField(_localizationKey);
                EditorGUILayout.PropertyField(_fontProfile);
            }

            if (!IsAuthoringBusy())
            {
                serializedObject.ApplyModifiedProperties();
            }

            UnityLocalizedText binding = (UnityLocalizedText)target;
            DrawScopeStatus(binding);
            DrawKeyStatus(binding);
        }

        private void DrawScopeStatus(UnityLocalizedText binding)
        {
            UnityLocalizationScope scope =
                binding.GetComponentInParent<UnityLocalizationScope>(true);
            if (scope == null)
            {
                EditorGUILayout.HelpBox(
                    "No parent UnityLocalizationScope owns this text. Add " +
                    "one below the Screen, Popup, or view root's " +
                    "UnityUIScope. It is discovered automatically.",
                    MessageType.Warning);
            }
        }

        private void DrawKeyStatus(UnityLocalizedText binding)
        {
            LocalizationConfig config = LocalizationConfigEditorUtility.GetActiveConfig();

            if (config == null)
            {
                DrawMissingConfig();
                return;
            }

            string key = _localizationKey.stringValue;

            if (!string.IsNullOrEmpty(key) && LocalizationConfigEditorUtility.GetKeys(config).Contains(key))
            {
                DrawValidKey(binding, config, key);
                return;
            }

            if (!string.IsNullOrEmpty(key))
            {
                EditorGUILayout.HelpBox(
                    $"Localization key '{key}' does not exist in the active config. Select another key or create it.",
                    MessageType.Error);
            }

            DrawKeyCreation(binding, config);
        }

        private static void DrawMissingConfig()
        {
            EditorGUILayout.HelpBox(
                "Choose the active LocalizationConfig in Localization Manager before selecting or creating keys.",
                MessageType.Warning);

            if (EditorUiLayout.PrimaryButton("Open Localization Manager"))
            {
                LocalizationManagerWindow.Open();
            }
        }

        private static void DrawValidKey(UnityLocalizedText binding, LocalizationConfig config, string key)
        {
            EditorGUILayout.LabelField(
                "Fallback Preview",
                LocalizationConfigEditorUtility.GetFallbackValue(config, key),
                EditorStyles.wordWrappedLabel);
            DrawFontCoverageStatus(binding, config, key);

            if (EditorUiLayout.PrimaryButton("Edit in Localization Manager"))
            {
                LocalizationManagerWindow.Open(config, key);
            }
        }

        private void DrawKeyCreation(UnityLocalizedText binding, LocalizationConfig config)
        {
            TMP_Text textTarget = binding.Target;
            string fallbackValue = textTarget != null ? textTarget.text ?? string.Empty : string.Empty;
            DrawReuseSuggestion(config, fallbackValue);

            EditorGUILayout.Space(EditorUiMetrics.InnerSpacing);
            _proposedKey = EditorGUILayout.TextField("New Key", _proposedKey);

            using (new EditorGUI.DisabledScope(
                       IsAuthoringBusy() ||
                       string.IsNullOrWhiteSpace(_proposedKey) ||
                       textTarget == null ||
                       string.IsNullOrWhiteSpace(fallbackValue)))
            {
                if (EditorUiLayout.PrimaryButton("Create Key from Current Text") && !IsAuthoringBusy())
                {
                    CreateKey(config, fallbackValue);
                }
            }
        }

        private void DrawReuseSuggestion(LocalizationConfig config, string fallbackValue)
        {
            List<string> matches = LocalizationConfigEditorUtility.FindKeysByFallbackValue(config, fallbackValue);

            if (matches.Count == 0)
            {
                return;
            }

            string existing = matches[0];

            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.HelpBox($"The same fallback text already uses '{existing}'.", MessageType.Info);

                using (EditorUiProperty.AuthoringBusyScope())
                {
                    if (EditorUiLayout.CompactButton("Reuse"))
                    {
                        AssignKey(existing);
                    }
                }
            }
        }

        private void CreateKey(LocalizationConfig config, string fallbackValue)
        {
            if (LocalizationManagerWindow.TryCreateKey(config, _proposedKey, fallbackValue, out string error))
            {
                AssignKey(_proposedKey.Trim());
            }
            else if (!string.IsNullOrEmpty(error))
            {
                EditorUtility.DisplayDialog("Create Localization Key", error, "OK");
            }
        }

        private static void DrawFontCoverageStatus(UnityLocalizedText binding, LocalizationConfig config, string key)
        {
            LocalizationFontCoverageProfile profile =
                LocalizationFontCoverageUtility.FindProfile(config);
            if (profile == null)
            {
                return;
            }

            TMP_Text textTarget = binding.Target;
            if (textTarget != null &&
                profile.PrimaryFont != null &&
                textTarget.font != profile.PrimaryFont)
            {
                EditorGUILayout.HelpBox(
                    $"This label uses '{textTarget.font?.name ?? "None"}', " +
                    $"but the Localization font profile checks " +
                    $"'{profile.PrimaryFont.name}'.",
                    MessageType.Warning);
            }

            if (!LocalizationFontCoverageUtility.AreFallbacksApplied(profile))
            {
                EditorGUILayout.HelpBox(
                    "The Localization font profile fallback chain is not " +
                    "fully applied to its primary TMP font.",
                    MessageType.Warning);
            }

            try
            {
                if (LocalizationFontCoverageUtility.TryFindMissingForKey(profile, key, out string message))
                {
                    EditorGUILayout.HelpBox(message, MessageType.Warning);
                }
            }
            catch (Exception exception)
            {
                EditorGUILayout.HelpBox(
                    "Font coverage could not be checked: " +
                    exception.Message,
                    MessageType.Warning);
            }
        }

        private void AssignKey(string key)
        {
            if (target == null || IsAuthoringBusy())
            {
                return;
            }

            serializedObject.Update();
            _localizationKey.stringValue = key ?? string.Empty;
            serializedObject.ApplyModifiedProperties();
            EditorUtility.SetDirty(target);
        }

        private static bool IsAuthoringBusy() => !CanAuthor(
            EditorApplication.isPlayingOrWillChangePlaymode,
            EditorApplication.isCompiling,
            EditorApplication.isUpdating);

        private static bool CanAuthor(bool isPlaying, bool isCompiling, bool isUpdating) =>
            !isPlaying && !isCompiling && !isUpdating;

        private static string BuildSuggestedKey(Transform transform)
        {
            List<string> segments = new List<string>();
            Transform current = transform;
            while (current != null && segments.Count < 3)
            {
                string segment = NormalizeSegment(current.name);
                if (!string.IsNullOrEmpty(segment))
                {
                    segments.Add(segment);
                }
                current = current.parent;
            }
            segments.Reverse();
            return string.Join(".", segments);
        }

        private static string NormalizeSegment(string value)
        {
            StringBuilder builder = new StringBuilder();
            bool previousWasSeparator = true;
            for (int index = 0; index < (value?.Length ?? 0); index++)
            {
                char character = value[index];
                if (!char.IsLetterOrDigit(character))
                {
                    if (!previousWasSeparator && builder.Length > 0)
                    {
                        builder.Append('_');
                    }
                    previousWasSeparator = true;
                    continue;
                }

                if (char.IsUpper(character) &&
                    !previousWasSeparator &&
                    builder.Length > 0 &&
                    builder[builder.Length - 1] != '_')
                {
                    builder.Append('_');
                }
                builder.Append(char.ToLowerInvariant(character));
                previousWasSeparator = false;
            }

            return builder.ToString().Trim('_');
        }
    }
}
