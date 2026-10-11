using Game.Settings;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;
using UnityArchitect.Platforms.Unity.Localization;
using UnityArchitect.Platforms.Unity.Quality;

namespace Game.Editor
{
    [CustomEditor(typeof(GameSettingsDefaults))]
    internal sealed class GameSettingsDefaultsInspector : UnityEditor.Editor
    {
        [SerializeField]
        private LocalizationConfig localization;
        [SerializeField]
        private QualityConfig quality;
        [SerializeField]
        private bool selectionInitialized;
        private SettingsEditorUtility.SelectionSnapshot _snapshot;

        private void OnEnable()
        {
            if (!selectionInitialized)
            {
                localization = SettingsEditorUtility.FindLocalization();
                quality = SettingsEditorUtility.FindQuality();
                selectionInitialized = true;
            }
            _snapshot = new SettingsEditorUtility.SelectionSnapshot();
            _snapshot.Changed += Repaint;
            _snapshot.Select((GameSettingsDefaults)target, localization, quality);
        }

        private void OnDisable()
        {
            _snapshot?.Dispose();
            _snapshot = null;
        }

        public override void OnInspectorGUI()
        {
            EditorGUI.BeginChangeCheck();
            localization = (LocalizationConfig)EditorGUILayout.ObjectField(
                "Localization", localization, typeof(LocalizationConfig), false);
            quality = (QualityConfig)EditorGUILayout.ObjectField(
                "Quality", quality, typeof(QualityConfig), false);
            if (EditorGUI.EndChangeCheck())
            {
                _snapshot.Select((GameSettingsDefaults)target, localization, quality);
            }
            EditorGUILayout.HelpBox(
                "These configs provide Editor choices and validation. " +
                "Choose the same configs as the application's installers.", MessageType.Info);
            if (!SettingsEditorUtility.CanEdit)
            {
                EditorGUILayout.HelpBox(
                    "Settings are read-only during Play Mode, compilation and import.", MessageType.Info);
            }
            serializedObject.Update();
            using (new EditorGUI.DisabledScope(!SettingsEditorUtility.CanEdit))
            {
                DrawPropertiesExcluding(serializedObject, "m_Script", "languageCode", "qualityPresetId");
                SettingsEditorUtility.DrawSelector(serializedObject.FindProperty("languageCode"),
                    "Language Code", _snapshot.Locales, _snapshot.LocaleError,
                    value => SettingsEditorUtility.ValidateLanguage(value, localization));
                SettingsEditorUtility.DrawSelector(serializedObject.FindProperty("qualityPresetId"),
                    "Quality Preset", _snapshot.Presets, _snapshot.QualityError,
                    value => SettingsEditorUtility.ValidateQuality(value, quality));
                if (SettingsEditorUtility.CanEdit && serializedObject.ApplyModifiedProperties())
                {
                    _snapshot.Invalidate();
                }
            }
            EditorGUILayout.HelpBox(
                _snapshot.ValidationError ?? "Defaults, localization, and quality are valid.",
                _snapshot.ValidationError == null ? MessageType.Info : MessageType.Warning);
            if (EditorUiLayout.PrimaryButton("Open Settings Manager"))
            {
                SettingsManagerWindow.Open((GameSettingsDefaults)target);
            }
        }
    }
}
