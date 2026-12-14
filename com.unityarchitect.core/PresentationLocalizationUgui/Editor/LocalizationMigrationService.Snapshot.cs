using System;
using System.IO;
using System.Security.Cryptography;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace UnityArchitect.Platforms.Unity.Localization.Editor
{
    internal static partial class LocalizationMigrationService
    {
        internal sealed class Candidate
        {
            internal ScanSnapshot Snapshot;
            public string AssetPath;
            public string DisplayPath;
            public string TransformIndexPath;
            public string CurrentText;
            public string SuggestedKey;
            public string Warning;
            public bool IsScene;
            public bool IsSelected = true;
            public bool CanApply = true;
        }

        internal sealed class ScanSnapshot
        {
            private readonly LocalizationConfig _config;
            private readonly string _configJson;
            private readonly string _configHash;
            private readonly string _assetPath;
            private readonly string _assetHash;
            private readonly Hash128 _dependencyHash;
            private readonly string _assetGuid;
            private readonly string _indexPath;
            private readonly string _text;
            private readonly bool _isScene;

            internal ScanSnapshot(LocalizationConfig config, string configJson,
                string assetPath, string assetHash, Candidate candidate)
            {
                _config = config;
                _configJson = configJson;
                _configHash = GetFileHash(AssetDatabase.GetAssetPath(config));
                _assetPath = assetPath;
                _assetHash = assetHash;
                _dependencyHash = AssetDatabase.GetAssetDependencyHash(assetPath);
                _assetGuid = AssetDatabase.AssetPathToGUID(assetPath);
                _indexPath = candidate.TransformIndexPath;
                _text = candidate.CurrentText;
                _isScene = candidate.IsScene;
            }

            internal void ValidateConfig(LocalizationConfig config)
            {
                if (config != _config || EditorJsonUtility.ToJson(config) != _configJson ||
                    GetFileHash(AssetDatabase.GetAssetPath(config)) != _configHash)
                {
                    throw new InvalidOperationException("Localization config changed. Scan again.");
                }
            }

            internal void Validate(LocalizationConfig config, Candidate candidate)
            {
                ValidateConfig(config);
                if (candidate.AssetPath != _assetPath || candidate.TransformIndexPath != _indexPath ||
                    candidate.CurrentText != _text || candidate.IsScene != _isScene ||
                    !File.Exists(_assetPath) || GetFileHash(_assetPath) != _assetHash ||
                    AssetDatabase.AssetPathToGUID(_assetPath) != _assetGuid ||
                    AssetDatabase.GetAssetDependencyHash(_assetPath) != _dependencyHash)
                {
                    throw new InvalidOperationException($"Asset changed since scan: {_assetPath}. Scan again.");
                }
            }
        }
    }
}
