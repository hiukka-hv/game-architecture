using System;
using UnityEditor;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor
{
    internal sealed class OptimizationAssetPostprocessor : AssetPostprocessor
    {
        private const uint ProcessorVersion = 1;
        private static readonly OptimizationRuleResolver RuleResolver =
            new OptimizationRuleResolver();

        private static string _cachedGuid;
        private static OptimizationProjectConfig _cachedConfig;
        private static int _suppressionCount;

        public override uint GetVersion()
        {
            return ProcessorVersion;
        }

        private void OnPreprocessTexture()
        {
            if (IsSuppressed || !CanProcessPath(assetPath))
            {
                return;
            }

            OptimizationProjectConfig config = GetActiveConfig();
            if (config == null || !config.ApplyRulesOnImport)
            {
                return;
            }

            OptimizationModels.OptimizationProfile profile =
                RuleResolver.Resolve(
                    config,
                    assetPath,
                    OptimizationModels.AssetKind.Texture);
            if (profile != null && assetImporter is TextureImporter importer)
            {
                OptimizationApplyService.ApplyTexture(importer, profile);
            }
        }

        private void OnPreprocessAudio()
        {
            if (IsSuppressed || !CanProcessPath(assetPath))
            {
                return;
            }

            OptimizationProjectConfig config = GetActiveConfig();
            if (config == null || !config.ApplyRulesOnImport)
            {
                return;
            }

            OptimizationModels.OptimizationProfile profile =
                RuleResolver.Resolve(
                    config,
                    assetPath,
                    OptimizationModels.AssetKind.Audio);
            if (profile != null && assetImporter is AudioImporter importer)
            {
                OptimizationApplyService.ApplyAudio(importer, profile);
            }
        }

        internal static bool CanProcessPath(string path)
        {
            return !string.IsNullOrWhiteSpace(path) &&
                   path.StartsWith(
                       "Assets/",
                       StringComparison.OrdinalIgnoreCase);
        }

        internal static IDisposable Suppress()
        {
            _suppressionCount++;
            return new SuppressionScope();
        }

        private static bool IsSuppressed => _suppressionCount > 0;

        private static OptimizationProjectConfig GetActiveConfig()
        {
            string guid = EditorPrefs.GetString(
                OptimizationProjectConfig.ActiveConfigGuidKey,
                string.Empty);
            if (string.IsNullOrEmpty(guid))
            {
                _cachedGuid = string.Empty;
                _cachedConfig = null;
                return null;
            }

            if (_cachedConfig != null && string.Equals(
                    _cachedGuid,
                    guid,
                    StringComparison.Ordinal))
            {
                return _cachedConfig;
            }

            _cachedGuid = guid;
            string path = AssetDatabase.GUIDToAssetPath(guid);
            _cachedConfig = string.IsNullOrEmpty(path)
                ? null
                : AssetDatabase.LoadAssetAtPath<OptimizationProjectConfig>(
                    path);
            return _cachedConfig;
        }

        private sealed class SuppressionScope : IDisposable
        {
            private bool _isDisposed;

            public void Dispose()
            {
                if (_isDisposed)
                {
                    return;
                }

                _isDisposed = true;
                _suppressionCount = Math.Max(0, _suppressionCount - 1);
            }
        }
    }
}
