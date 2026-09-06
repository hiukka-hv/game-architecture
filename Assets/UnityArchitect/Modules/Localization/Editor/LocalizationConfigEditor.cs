using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;
using UnityArchitect.Platforms.Unity.Localization;
using UnityArchitect.Systems.Localization;

namespace UnityArchitect.Platforms.Unity.Localization.Editor
{
    [CustomEditor(typeof(LocalizationConfig))]
    public sealed class LocalizationConfigEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            EditorUiLayout.DrawSectionHeader("Localization Overview");
            EditorGUILayout.HelpBox(
                "Use Localization Manager to keep locale and key changes " +
                "synchronized across every language.",
                MessageType.Info);

            DrawSummary();
            EditorGUILayout.Space(8f);

            EditorUiLayout.DrawSectionHeader("Catalog Actions");
            float actionWidth = 0f;
            actionWidth = EditorUiLayout.AccumulateButtonGroupWidth(
                actionWidth,
                "Open Localization Manager",
                EditorUiStyles.PrimaryButton,
                0f);
            actionWidth = EditorUiLayout.AccumulateButtonGroupWidth(
                actionWidth,
                "Validate Localization",
                EditorUiStyles.CompactButton,
                84f);
            if (EditorUiLayout.PrimaryButton(
                    "Open Localization Manager",
                    actionWidth))
            {
                LocalizationManagerWindow.Open(
                    (LocalizationConfig)target);
            }

            if (EditorUiLayout.CompactButton(
                    "Validate Localization",
                    actionWidth))
            {
                ValidateConfig();
            }
        }

        private void DrawSummary()
        {
            try
            {
                LocalizationConfig config = (LocalizationConfig)target;
                IReadOnlyList<LocalizationTable> tables =
                    config.CreateTables();
                HashSet<string> allKeys =
                    new HashSet<string>(StringComparer.Ordinal);

                for (int tableIndex = 0;
                     tableIndex < tables.Count;
                     tableIndex++)
                {
                    foreach (string key in tables[tableIndex].Entries.Keys)
                    {
                        allKeys.Add(key);
                    }
                }

                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    EditorGUILayout.LabelField(
                        "Configuration",
                        EditorUiStyles.SectionTitle);
                    EditorGUILayout.LabelField(
                        "Default Locale",
                        config.DefaultLocale);
                    EditorGUILayout.LabelField(
                        "Fallback Locale",
                        config.FallbackLocale);
                    EditorGUILayout.LabelField(
                        "Coverage",
                        $"{tables.Count} locales · {allKeys.Count} keys");

                    for (int tableIndex = 0;
                         tableIndex < tables.Count;
                         tableIndex++)
                    {
                        LocalizationTable table = tables[tableIndex];
                        int missing = allKeys.Count - table.Entries.Count;
                        EditorGUILayout.LabelField(
                            table.Locale,
                            missing == 0
                                ? $"{table.Entries.Count}/{allKeys.Count}"
                                : $"{table.Entries.Count}/{allKeys.Count} · " +
                                  $"{missing} using fallback");
                    }
                }
            }
            catch (Exception exception)
            {
                EditorGUILayout.HelpBox(
                    exception.Message,
                    MessageType.Error);
            }
        }

        private void ValidateConfig()
        {
            try
            {
                ((LocalizationConfig)target).Validate();
                EditorUtility.DisplayDialog(
                    "Localization",
                    "Localization config is valid.",
                    "OK");
            }
            catch (Exception exception)
            {
                EditorUtility.DisplayDialog(
                    "Localization Validation",
                    exception.Message,
                    "OK");
            }
        }
    }
}
