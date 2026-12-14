using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor
{
    internal sealed partial class OptimizationImporterGateway
    {
        internal bool TryGetActiveConfiguration(
            out string guid,
            out string fingerprint,
            out string error)
        {
            guid = string.Empty;
            fingerprint = string.Empty;
            error = string.Empty;

            try
            {
                if (!OptimizationProjectConfig.TryGetActive(
                        out OptimizationProjectConfig config) ||
                    config == null)
                {
                    error = "No active optimization config is registered.";
                    return false;
                }

                if (!config.TryGetIdentity(out guid, out fingerprint))
                {
                    error = "The active optimization config has no stable " +
                            "asset identity.";
                    return false;
                }

                return true;
            }
            catch (Exception exception)
            {
                error = "Could not inspect the active optimization config: " +
                        exception.Message;
                return false;
            }
        }

        internal bool TryGetActivePlatform(
            out OptimizationModels.PlatformDescriptor platform,
            out string error)
        {
            platform = null;
            error = string.Empty;

            try
            {
                platform = new OptimizationPlatformResolver().ResolveActive();
                if (platform == null || !platform.IsSupported ||
                    platform.Group == BuildTargetGroup.Unknown)
                {
                    error = "The active build target is not supported by the " +
                            "optimization importer transaction.";
                    return false;
                }

                return true;
            }
            catch (Exception exception)
            {
                error = "Could not resolve the active build target: " +
                        exception.Message;
                return false;
            }
        }

        internal bool TryResolveImporter(
            string assetGuid,
            string expectedPath,
            bool requireExpectedPath,
            OptimizationModels.AssetKind assetKind,
            out ResolvedImporter resolved,
            out string error)
        {
            resolved = null;
            error = string.Empty;

            if (string.IsNullOrWhiteSpace(assetGuid))
            {
                error = "An importer transaction entry has no asset GUID.";
                return false;
            }

            try
            {
                if (!TryResolveAssetPath(
                        assetGuid,
                        expectedPath,
                        requireExpectedPath,
                        out string path,
                        out error))
                {
                    return false;
                }

                string resolvedGuid = AssetDatabase.AssetPathToGUID(path);
                AssetImporter importer = AssetImporter.GetAtPath(path);
                if (importer == null)
                {
                    error = $"No importer exists for asset {path}.";
                    return false;
                }

                if (!ImporterMatchesKind(importer, assetKind))
                {
                    error = $"Importer type changed for asset {path}.";
                    return false;
                }

                resolved = new ResolvedImporter(
                    resolvedGuid,
                    path,
                    importer);
                return true;
            }
            catch (Exception exception)
            {
                error = $"Could not resolve asset GUID {assetGuid}: " +
                        exception.Message;
                return false;
            }
        }

        private static bool TryResolveAssetPath(
            string assetGuid,
            string expectedPath,
            bool requireExpectedPath,
            out string path,
            out string error)
        {
            error = string.Empty;
            path = AssetDatabase.GUIDToAssetPath(assetGuid);
            if (string.IsNullOrEmpty(path))
            {
                error = $"Asset GUID {assetGuid} no longer resolves.";
                return false;
            }

            if (requireExpectedPath && !string.Equals(
                    path,
                    expectedPath,
                    StringComparison.OrdinalIgnoreCase))
            {
                error = $"Asset {assetGuid} moved from {expectedPath} " +
                        $"to {path}.";
                return false;
            }

            string resolvedGuid = AssetDatabase.AssetPathToGUID(path);
            if (!string.Equals(
                    resolvedGuid,
                    assetGuid,
                    StringComparison.OrdinalIgnoreCase))
            {
                error = $"Asset path {path} no longer maps to GUID " +
                        $"{assetGuid}.";
                return false;
            }

            return true;
        }

        internal bool IsEditorReady(out string error)
        {
            error = string.Empty;
            if (EditorApplication.isPlayingOrWillChangePlaymode ||
                EditorApplication.isCompiling ||
                EditorApplication.isUpdating)
            {
                error = "Importer transactions are unavailable while the " +
                        "Editor is playing, compiling, or updating assets.";
                return false;
            }

            return true;
        }

        internal bool TryGetAssetFingerprint(
            string assetPath,
            out string fingerprint,
            out string error)
        {
            fingerprint = string.Empty;
            error = string.Empty;

            try
            {
                if (string.IsNullOrWhiteSpace(assetPath))
                {
                    error = "Cannot fingerprint an empty asset path.";
                    return false;
                }

                fingerprint = AssetDatabase.GetAssetDependencyHash(assetPath)
                    .ToString();
                if (string.IsNullOrEmpty(fingerprint))
                {
                    error = $"Asset {assetPath} has no dependency hash.";
                    return false;
                }

                return true;
            }
            catch (Exception exception)
            {
                error = $"Could not fingerprint asset {assetPath}: " +
                        exception.Message;
                return false;
            }
        }
    }
}
