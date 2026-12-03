using System;
using System.IO;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.Localization.Editor
{
    public sealed partial class LocalizationManagerWindow
    {
        private void CreateFontProfile()
        {
            string path = EditorUtility.SaveFilePanelInProject(
                "Create Localization Font Coverage Profile",
                "LocalizationFontCoverageProfile",
                "asset",
                "Choose where to save the Editor-only font coverage profile.");
            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            ExecuteFontAction(
                () =>
                {
                    LocalizationFontCoverageProfile profile =
                        CreateInstance<LocalizationFontCoverageProfile>();
                    AssetDatabase.CreateAsset(profile, path);
                    using (SerializedObject profileObject =
                           new SerializedObject(profile))
                    {
                        profileObject.FindProperty("localizationConfig")
                            .objectReferenceValue = _config;
                        if (TMP_Settings.instance != null)
                        {
                            profileObject.FindProperty("primaryFont")
                                .objectReferenceValue =
                                TMP_Settings.defaultFontAsset;
                        }
                        profileObject.ApplyModifiedPropertiesWithoutUndo();
                    }
                    AssetDatabase.SaveAssets();
                    SetFontProfile(profile);
                    _fontReport = null;
                    _fontPopulationStatus = string.Empty;
                    Selection.activeObject = profile;
                    _status = $"Created {path}";
                });
        }

        private void CreateDynamicFontAsset()
        {
            string sourceName = _fontProfile.DynamicSourceFont != null
                ? _fontProfile.DynamicSourceFont.name
                : "Localization";
            string path = EditorUtility.SaveFilePanelInProject(
                "Create Dynamic TMP Font Asset",
                sourceName + " SDF Dynamic",
                "asset",
                "Choose where to save the development font asset.");
            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            ExecuteFontAction(
                () =>
                {
                    TMP_FontAsset created =
                        LocalizationFontCoverageUtility
                            .CreateDynamicFontAsset(_fontProfile, path);
                    using (SerializedObject profileObject =
                           new SerializedObject(_fontProfile))
                    {
                        SerializedProperty fallbacks =
                            profileObject.FindProperty("fallbackFonts");
                        bool exists = false;
                        for (int index = 0;
                             index < fallbacks.arraySize;
                             index++)
                        {
                            if (fallbacks.GetArrayElementAtIndex(index)
                                    .objectReferenceValue == created)
                            {
                                exists = true;
                                break;
                            }
                        }
                        if (!exists)
                        {
                            int index = fallbacks.arraySize;
                            fallbacks.InsertArrayElementAtIndex(index);
                            fallbacks.GetArrayElementAtIndex(index)
                                .objectReferenceValue = created;
                            profileObject.ApplyModifiedProperties();
                        }
                    }
                    _fontReport = null;
                    _fontPopulationStatus = string.Empty;
                    Selection.activeObject = created;
                    _status = $"Created {path} and added it to the profile.";
                });
        }

        private void ExportFontCharacterSet()
        {
            string path = EditorUtility.SaveFilePanel(
                "Export Localization Character Set",
                Application.dataPath,
                "LocalizationCharacterSet",
                "txt");
            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            ExecuteFontAction(
                () =>
                {
                    File.WriteAllText(
                        path,
                        LocalizationFontCoverageUtility.BuildCharacterSet(_fontProfile),
                        new UTF8Encoding(false));
                    _status = $"Exported character set to {path}";
                });
        }
    }
}
