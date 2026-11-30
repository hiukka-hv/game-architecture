using System;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;
using UnityArchitect.Platforms.Unity.Logging;
using UnityArchitect.Systems.Logging;

namespace UnityArchitect.Platforms.Unity.Logging.Editor
{
    [CustomEditor(typeof(LogConfig))]
    internal sealed class LogConfigEditor :
        UnityEditor.Editor
    {
        private enum LogPreset
        {
            Development,
            Release,
            ErrorsOnly,
            Disabled
        }

        private bool _showLevels = true;
        private bool _showPreview;
        private GUIStyle _previewStyle;

        private void OnEnable()
        {
            _previewStyle =
                new GUIStyle(EditorStyles.label)
                {
                    richText = true
                };
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            SerializedProperty master =
                serializedObject.FindProperty("loggingEnabled");
            SerializedProperty sourceTag =
                serializedObject.FindProperty("sourceTag");
            SerializedProperty enableColors =
                serializedObject.FindProperty("enableEditorColors");
            SerializedProperty levels =
                serializedObject.FindProperty("levels");
            SerializedProperty releaseMinimum =
                serializedObject.FindProperty("releaseMinimumLevel");

            if (IsAuthoringBusy())
            {
                EditorGUILayout.HelpBox(
                    "Logging configuration is read-only during Play Mode, compilation or import.",
                    MessageType.Info);
            }

            using (new EditorGUI.DisabledScope(
                       IsAuthoringBusy()))
            {
                EditorGUILayout.PropertyField(
                    master,
                    new GUIContent("Logging Enabled"));

                EditorGUILayout.Space(5f);
                EditorUiLayout.DrawSectionHeader("Output Format");
                EditorGUILayout.PropertyField(
                    sourceTag,
                    new GUIContent("Source Tag"));
                EditorGUILayout.PropertyField(
                    enableColors,
                    new GUIContent("Color Prefixes In Editor"));

                using (new EditorGUI.DisabledScope(
                           !master.boolValue))
                {
                    DrawLevelEntries(
                        levels,
                        enableColors.boolValue);
                }

                DrawPresets(
                    master,
                    levels);

                EditorGUILayout.Space(8f);
                EditorUiLayout.DrawSectionHeader("Release Builds");
                EditorGUILayout.PropertyField(
                    releaseMinimum,
                    new GUIContent("Release Minimum Level"));
            }

            serializedObject.ApplyModifiedProperties();

            LogConfig config = (LogConfig)target;
            DrawStatus(
                config,
                levels);
            DrawPreview(config);
        }

        private void DrawLevelEntries(
            SerializedProperty levels,
            bool showColors)
        {
            EditorGUILayout.Space(5f);
            _showLevels =
                EditorGUILayout.Foldout(
                    _showLevels,
                    "Levels",
                    true);

            if (!_showLevels)
            {
                return;
            }

            for (int index = 0;
                 index < levels.arraySize;
                 index++)
            {
                SerializedProperty entry =
                    levels.GetArrayElementAtIndex(index);
                SerializedProperty level =
                    entry.FindPropertyRelative("level");
                SerializedProperty enabled =
                    entry.FindPropertyRelative("enabled");
                SerializedProperty tag =
                    entry.FindPropertyRelative("tag");
                SerializedProperty color =
                    entry.FindPropertyRelative("editorColor");

                string levelName =
                    Enum.GetName(
                        typeof(LogLevel),
                        level.intValue)
                    ?? $"Unknown ({level.intValue})";

                using (new EditorGUILayout.VerticalScope(
                           EditorStyles.helpBox))
                {
                    EditorGUILayout.LabelField(
                        levelName,
                        EditorUiStyles.SectionTitle);
                    EditorGUILayout.PropertyField(
                        enabled,
                        new GUIContent("Enabled"));
                    EditorGUILayout.PropertyField(
                        tag,
                        new GUIContent("Tag"));

                    if (showColors)
                    {
                        EditorGUILayout.PropertyField(
                            color,
                            new GUIContent("Editor Color"));
                    }
                }
            }
        }

        private void DrawPresets(
            SerializedProperty master,
            SerializedProperty levels)
        {
            EditorGUILayout.Space(8f);
            EditorUiLayout.DrawSectionHeader("Presets");

            using (new EditorGUILayout.HorizontalScope())
            {
                if (EditorUiLayout.CompactButton(
                        "Development",
                        104f))
                {
                    ApplyPreset(
                        LogPreset.Development,
                        master,
                        levels);
                }

                if (EditorUiLayout.CompactButton("Release", 104f))
                {
                    ApplyPreset(
                        LogPreset.Release,
                        master,
                        levels);
                }
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                if (EditorUiLayout.CompactButton("Errors Only", 104f))
                {
                    ApplyPreset(
                        LogPreset.ErrorsOnly,
                        master,
                        levels);
                }

                if (EditorUiLayout.CompactButton("Disabled", 104f))
                {
                    ApplyPreset(
                        LogPreset.Disabled,
                        master,
                        levels);
                }
            }
        }

        private void ApplyPreset(
            LogPreset preset,
            SerializedProperty master,
            SerializedProperty levels)
        {
            if (IsAuthoringBusy())
            {
                return;
            }
            Undo.RecordObject(
                target,
                $"Apply {preset} Logging Preset");

            master.boolValue =
                preset != LogPreset.Disabled;

            for (int index = 0;
                 index < levels.arraySize;
                 index++)
            {
                SerializedProperty entry =
                    levels.GetArrayElementAtIndex(index);
                LogLevel level =
                    (LogLevel)entry
                        .FindPropertyRelative("level")
                        .intValue;
                entry.FindPropertyRelative("enabled").boolValue =
                    IsEnabledByPreset(
                        preset,
                        level);
            }

            serializedObject.ApplyModifiedProperties();
            EditorUtility.SetDirty(target);
        }

        private static bool IsAuthoringBusy()
        {
            return !CanAuthor(EditorApplication.isPlayingOrWillChangePlaymode,
                EditorApplication.isCompiling, EditorApplication.isUpdating);
        }

        internal static bool CanAuthor(bool isPlayingOrChanging, bool isCompiling, bool isUpdating)
        {
            return !isPlayingOrChanging && !isCompiling && !isUpdating;
        }

        private static bool IsEnabledByPreset(
            LogPreset preset,
            LogLevel level)
        {
            if (preset == LogPreset.Development)
            {
                return true;
            }

            if (preset == LogPreset.Release)
            {
                return (int)level >=
                       (int)LogLevel.Information;
            }

            if (preset == LogPreset.ErrorsOnly)
            {
                return (int)level >=
                       (int)LogLevel.Error;
            }

            return false;
        }

        private static void DrawStatus(
            LogConfig config,
            SerializedProperty levels)
        {
            int enabled = 0;
            if (config.LoggingEnabled)
            {
                for (int index = 0;
                     index < levels.arraySize;
                     index++)
                {
                    if (levels
                        .GetArrayElementAtIndex(index)
                        .FindPropertyRelative("enabled")
                        .boolValue)
                    {
                        enabled++;
                    }
                }
            }

            EditorGUILayout.HelpBox(
                config.LoggingEnabled
                    ? $"{enabled} / {levels.arraySize} levels enabled."
                    : "Logging is disabled by the master switch.",
                MessageType.Info);

            if ((int)config.ReleaseMinimumLevel < (int)LogLevel.Information &&
                config.HasEnabledLevelBelow(
                    LogLevel.Information))
            {
                EditorGUILayout.HelpBox(
                    "Release builds will emit verbose logging below Information. " +
                    "Raise Release Minimum Level unless this output is required.",
                    MessageType.Warning);
            }
        }

        private void DrawPreview(LogConfig config)
        {
            EditorGUILayout.Space(5f);
            _showPreview =
                EditorGUILayout.Foldout(
                    _showPreview,
                    "Output Preview",
                    true);

            if (!_showPreview)
            {
                return;
            }

            Array values =
                Enum.GetValues(typeof(LogLevel));
            for (int index = 0;
                 index < values.Length;
                 index++)
            {
                LogLevel level =
                    (LogLevel)values.GetValue(index);
                string prefix =
                    config.GetPlainPrefix(level);

                if (config.EnableEditorColors)
                {
                    prefix = string.Concat(
                        "<color=#",
                        ColorUtility.ToHtmlStringRGB(
                            config.GetEditorColor(level)),
                        ">",
                        prefix,
                        "</color>");
                }

                EditorGUILayout.LabelField(
                    $"{prefix} Example message",
                    _previewStyle);
            }
        }
    }
}
