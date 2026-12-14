using System;
using System.IO;
using System.Security.Cryptography;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.Localization.Editor
{
    internal static partial class LocalizationMigrationService
    {
        private static void EnsureIdle()
        {
            if (EditorUiProperty.IsAuthoringBusy())
            {
                throw new InvalidOperationException("Wait until the Editor is idle before migrating.");
            }
        }

        private static void EnsureSavedConfig(LocalizationConfig config)
        {
            string path = AssetDatabase.GetAssetPath(config);
            if (string.IsNullOrEmpty(path) || !File.Exists(path) || EditorUtility.IsDirty(config))
            {
                throw new InvalidOperationException("Save the LocalizationConfig before scanning or applying.");
            }
        }

        private static void EnsureClosedAsset(string path)
        {
            for (int index = 0; index < SceneManager.sceneCount; index++)
            {
                if (SceneManager.GetSceneAt(index).path == path)
                {
                    throw new InvalidOperationException($"Close scene '{path}' before migrating it.");
                }
            }

            PrefabStage stage = PrefabStageUtility.GetCurrentPrefabStage();
            if (stage != null && stage.assetPath == path)
            {
                throw new InvalidOperationException($"Close Prefab Mode for '{path}' before migrating it.");
            }

            UnityEngine.Object asset = AssetDatabase.LoadMainAssetAtPath(path);
            if (asset != null && EditorUtility.IsDirty(asset))
            {
                throw new InvalidOperationException($"Save '{path}' before migrating it.");
            }
        }

        private static string GetFileHash(string path)
        {
            using (SHA256 hash = SHA256.Create())
            using (FileStream stream = File.OpenRead(path))
            {
                return Convert.ToBase64String(hash.ComputeHash(stream));
            }
        }
    }
}
