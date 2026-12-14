using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;
using UnityArchitect.Platforms.Unity.Localization;
using UnityArchitect.Systems.Localization;

namespace UnityArchitect.Platforms.Unity.Localization.Editor
{
    /// <summary>
    /// Inspector for <see cref="LocalizationConfig"/>.
    /// </summary>
    [CustomEditor(typeof(LocalizationConfig))]
    public sealed class LocalizationConfigEditor : UnityEditor.Editor
    {
        private SummarySnapshot _summary;
        private int _sourceVersion;
        private bool _isEnabled;
        private bool _refreshPending;

        private void OnEnable()
        {
            _isEnabled = true;
            EditorApplication.projectChanged += QueueRefresh;
            EditorApplication.update += CheckSourceVersion;
            Undo.undoRedoPerformed += QueueRefresh;
            QueueRefresh();
        }

        private void OnDisable()
        {
            _isEnabled = false;
            EditorApplication.projectChanged -= QueueRefresh;
            EditorApplication.update -= CheckSourceVersion;
            Undo.undoRedoPerformed -= QueueRefresh;
            EditorApplication.delayCall -= RefreshSnapshot;
            _refreshPending = false;
            _summary = null;
        }

        private void CheckSourceVersion()
        {
            if (_isEnabled && target != null &&
                _sourceVersion != EditorUtility.GetDirtyCount(target))
            {
                QueueRefresh();
            }
        }

        private void QueueRefresh()
        {
            if (!_isEnabled || _refreshPending)
            {
                return;
            }
            _refreshPending = true;
            EditorApplication.delayCall += RefreshSnapshot;
            Repaint();
        }

        private void RefreshSnapshot()
        {
            EditorApplication.delayCall -= RefreshSnapshot;
            if (!_isEnabled || !_refreshPending || target == null)
            {
                return;
            }
            _refreshPending = false;
            _summary = BuildSummary((LocalizationConfig)target);
            _sourceVersion = EditorUtility.GetDirtyCount(target);
            Repaint();
        }

        public override void OnInspectorGUI()
        {
            using (EditorUiPage.Card("Localization Overview"))
            {
                EditorUiPage.Hint(
                    "Use Localization Manager to keep locale and key changes " +
                    "synchronized across every language.");

                serializedObject.Update();
                EditorGUILayout.PropertyField(serializedObject.FindProperty("extendsAnotherConfig"));
                serializedObject.ApplyModifiedProperties();

                DrawSummary();
                EditorGUILayout.Space(EditorUiMetrics.OuterPadding);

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
                if (EditorUiLayout.PrimaryButton("Open Localization Manager", actionWidth))
                {
                    LocalizationManagerWindow.Open((LocalizationConfig)target);
                }

                if (EditorUiLayout.CompactButton("Validate Localization", actionWidth))
                {
                    ValidateConfig();
                }
            }
        }

        private void DrawSummary()
        {
            if (_refreshPending || _summary == null)
            {
                EditorUiPage.Hint("Updating localization summary…");
                return;
            }
            if (_summary.Error != null)
            {
                EditorGUILayout.HelpBox(_summary.Error, MessageType.Error);
                return;
            }
            using (EditorUiPage.Card())
            {
                EditorGUILayout.LabelField("Configuration", EditorUiStyles.SectionTitle);
                EditorGUILayout.LabelField("Default Locale", _summary.DefaultLocale);
                EditorGUILayout.LabelField("Fallback Locale", _summary.FallbackLocale);
                EditorGUILayout.LabelField("Coverage", _summary.Coverage);
                for (int index = 0; index < _summary.Locales.Length; index++)
                {
                    EditorGUILayout.LabelField(_summary.Locales[index], _summary.Counts[index]);
                }
            }
        }

        private static SummarySnapshot BuildSummary(LocalizationConfig config)
        {
            try
            {
                IReadOnlyList<LocalizationTable> tables = config.CreateTables();
                HashSet<string> allKeys = new HashSet<string>(StringComparer.Ordinal);
                for (int index = 0; index < tables.Count; index++)
                {
                    foreach (string key in tables[index].Entries.Keys)
                    {
                        allKeys.Add(key);
                    }
                }
                string[] locales = new string[tables.Count];
                string[] counts = new string[tables.Count];
                for (int index = 0; index < tables.Count; index++)
                {
                    LocalizationTable table = tables[index];
                    int missing = allKeys.Count - table.Entries.Count;
                    locales[index] = table.Locale;
                    counts[index] = missing == 0
                        ? $"{table.Entries.Count}/{allKeys.Count}"
                        : $"{table.Entries.Count}/{allKeys.Count} · {missing} using fallback";
                }
                return new SummarySnapshot(config.DefaultLocale, config.FallbackLocale,
                    $"{tables.Count} locales · {allKeys.Count} keys", locales, counts, null);
            }
            catch (Exception exception)
            {
                return new SummarySnapshot(null, null, null,
                    Array.Empty<string>(), Array.Empty<string>(), exception.Message);
            }
        }

        private void ValidateConfig()
        {
            QueueRefresh();
            RefreshSnapshot();
            try
            {
                ((LocalizationConfig)target).Validate();
                EditorUtility.DisplayDialog("Localization", "Localization config is valid.", "OK");
            }
            catch (Exception exception)
            {
                EditorUtility.DisplayDialog("Localization Validation", exception.Message, "OK");
            }
        }

        private sealed class SummarySnapshot
        {
            public string DefaultLocale { get; }
            public string FallbackLocale { get; }
            public string Coverage { get; }
            public string[] Locales { get; }
            public string[] Counts { get; }
            public string Error { get; }

            public SummarySnapshot(string defaultLocale, string fallbackLocale,
                string coverage, string[] locales, string[] counts, string error)
            {
                DefaultLocale = defaultLocale;
                FallbackLocale = fallbackLocale;
                Coverage = coverage;
                Locales = locales;
                Counts = counts;
                Error = error;
            }
        }
    }
}
