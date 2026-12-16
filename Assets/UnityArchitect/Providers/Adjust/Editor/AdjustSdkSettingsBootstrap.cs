using System.IO;
using UnityEditor;
using UnityEngine;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace UnityArchitect.Platforms.Unity.Adjust.Editor
{
    /// <summary>
    /// Creates the Adjust SDK's own settings (iOS frameworks, Android permissions, deep links) at
    /// <c>Assets/Adjust/Resources/AdjustSettings.asset</c> once the package is imported, so a game sees and commits
    /// them before its first build; the SDK itself makes them only at a build or from its prefab's Inspector. Never
    /// replaces settings that exist, and does nothing in the source repository or in batch mode.
    /// </summary>
    [InitializeOnLoad]
    internal static class AdjustSdkSettingsBootstrap
    {
        internal const string SettingsPath = "Assets/Adjust/Resources/AdjustSettings.asset";

        static AdjustSdkSettingsBootstrap()
        {
            if (Application.isBatchMode || PackageInfo.FindForAssembly(typeof(AdjustSdkSettingsBootstrap).Assembly) == null)
            {
                return;
            }

            EditorApplication.delayCall += () => EnsureSettings();
        }

        /// <summary>Creates the SDK settings when the project has none; returns the path it wrote, or null.</summary>
        internal static string EnsureSettings(string path = SettingsPath)
        {
            if (AssetDatabase.FindAssets("t:" + nameof(AdjustSdk.AdjustSettings)).Length > 0 || File.Exists(path))
            {
                return null;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(path) ?? path);
            AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<AdjustSdk.AdjustSettings>(), path);
            AssetDatabase.SaveAssets();
            Debug.Log($"Adjust: created the SDK settings at {path}. Set them up and commit the file.");
            return path;
        }
    }
}
