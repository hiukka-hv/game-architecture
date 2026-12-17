using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor
{
    internal sealed partial class OptimizationImporterGateway
    {
        internal bool TryWriteRestorePointAtomically(
            string path,
            RestorePointState restorePoint,
            out string error)
        {
            error = string.Empty;
            if (!TryValidateRestorePoint(restorePoint, out error))
            {
                return false;
            }

            string temporaryPath = string.Empty;
            try
            {
                string directory = Path.GetDirectoryName(path);
                if (string.IsNullOrEmpty(directory))
                {
                    error = "The restore point path has no directory.";
                    return false;
                }

                Directory.CreateDirectory(directory);
                temporaryPath = path + ".tmp-" + Guid.NewGuid().ToString("N");
                string json = JsonUtility.ToJson(restorePoint, false);
                WriteDurably(temporaryPath, json);
                if (!TryVerifyTemporaryRestorePoint(temporaryPath, json, out error))
                {
                    return false;
                }

                if (File.Exists(path))
                {
                    File.Replace(temporaryPath, path, null);
                }
                else
                {
                    File.Move(temporaryPath, path);
                }

                temporaryPath = string.Empty;
                return true;
            }
            catch (Exception exception)
            {
                error = "Could not atomically write restore point: " +
                        exception.Message;
                return false;
            }
            finally
            {
                DeleteTemporaryFile(temporaryPath);
            }
        }

        private static void WriteDurably(string path, string json)
        {
            var encoding = new UTF8Encoding(false);
            using (var stream = new FileStream(
                       path,
                       FileMode.CreateNew,
                       FileAccess.Write,
                       FileShare.None))
            using (var writer = new StreamWriter(stream, encoding))
            {
                writer.Write(json);
                writer.Flush();
                stream.Flush(true);
            }
        }

        private bool TryVerifyTemporaryRestorePoint(string temporaryPath, string json, out string error)
        {
            if (!TryReadRestorePoint(
                    temporaryPath,
                    out RestorePointState loaded,
                    out error))
            {
                error = "Restore point temp validation failed: " + error;
                return false;
            }

            if (!string.Equals(
                    json,
                    JsonUtility.ToJson(loaded, false),
                    StringComparison.Ordinal))
            {
                error = "Restore point temp validation changed its " +
                        "payload.";
                return false;
            }

            return true;
        }

        private static void DeleteTemporaryFile(string temporaryPath)
        {
            if (string.IsNullOrEmpty(temporaryPath))
            {
                return;
            }

            try
            {
                if (File.Exists(temporaryPath))
                {
                    File.Delete(temporaryPath);
                }
            }
            catch (Exception)
            {
                // A failed transaction never relies on its temp file.
            }
        }

        internal bool TryReadRestorePoint(
            string path,
            out RestorePointState restorePoint,
            out string error)
        {
            restorePoint = null;
            error = string.Empty;

            try
            {
                if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
                {
                    error = "The restore point does not exist.";
                    return false;
                }

                restorePoint = JsonUtility.FromJson<RestorePointState>(
                    File.ReadAllText(path));
                if (!TryValidateRestorePoint(restorePoint, out error))
                {
                    restorePoint = null;
                    return false;
                }

                return true;
            }
            catch (Exception exception)
            {
                error = "Could not read restore point: " + exception.Message;
                restorePoint = null;
                return false;
            }
        }

        private static bool TryValidateRestorePoint(
            RestorePointState restorePoint,
            out string error)
        {
            error = GetRestorePointError(restorePoint) ?? string.Empty;
            return error.Length == 0;
        }

        /// <summary>Returns the first structural problem of the restore point, or null when it is valid.</summary>
        private static string GetRestorePointError(RestorePointState restorePoint)
        {
            if (restorePoint == null)
            {
                return "Restore point JSON is empty.";
            }

            if (restorePoint.schemaVersion != RestorePointSchemaVersion)
            {
                return $"Restore point schema {restorePoint.schemaVersion} is unsupported.";
            }

            if (!HasCompleteHeader(restorePoint))
            {
                return "Restore point header is incomplete.";
            }

            if (!IsPlatformConsistent(restorePoint.platform))
            {
                return "Restore point platform tuple is inconsistent.";
            }

            if (restorePoint.isCommitted && string.IsNullOrWhiteSpace(restorePoint.committedAtUtc))
            {
                return "A committed restore point has no commit time.";
            }

            if (restorePoint.isRestored && string.IsNullOrWhiteSpace(restorePoint.restoredAtUtc))
            {
                return "A restored restore point has no restore time.";
            }

            var guids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int index = 0; index < restorePoint.assets.Count; index++)
            {
                string assetError = GetAssetError(restorePoint, restorePoint.assets[index], guids);

                if (assetError != null)
                {
                    return assetError;
                }
            }

            return null;
        }

        private static bool HasCompleteHeader(RestorePointState restorePoint)
        {
            PlatformState platform = restorePoint.platform;

            return !string.IsNullOrWhiteSpace(restorePoint.transactionId) &&
                   !string.IsNullOrWhiteSpace(restorePoint.createdAtUtc) &&
                   !string.IsNullOrWhiteSpace(restorePoint.configGuid) &&
                   !string.IsNullOrWhiteSpace(restorePoint.configFingerprint) &&
                   platform != null &&
                   Enum.IsDefined(typeof(BuildTarget), platform.buildTarget) &&
                   Enum.IsDefined(typeof(BuildTargetGroup), platform.buildTargetGroup) &&
                   platform.buildTargetGroup != (int)BuildTargetGroup.Unknown &&
                   !string.IsNullOrWhiteSpace(platform.importerPlatformName) &&
                   restorePoint.assets != null &&
                   restorePoint.assets.Count > 0;
        }

        private static bool IsPlatformConsistent(PlatformState platform)
        {
            BuildTargetGroup expectedGroup = BuildPipeline.GetBuildTargetGroup((BuildTarget)platform.buildTarget);
            string expectedName = OptimizationPlatformResolver.GetImporterPlatformName(expectedGroup);

            return expectedGroup == (BuildTargetGroup)platform.buildTargetGroup &&
                   !string.IsNullOrEmpty(expectedName) &&
                   string.Equals(expectedName, platform.importerPlatformName, StringComparison.Ordinal);
        }

        private static string GetAssetError(RestorePointState restorePoint, AssetState asset, HashSet<string> guids)
        {
            if (asset == null ||
                string.IsNullOrWhiteSpace(asset.assetGuid) ||
                string.IsNullOrWhiteSpace(asset.assetPath) ||
                string.IsNullOrWhiteSpace(asset.preApplyFingerprint) ||
                (restorePoint.isCommitted && string.IsNullOrWhiteSpace(asset.postApplyFingerprint)) ||
                !guids.Add(asset.assetGuid) ||
                (asset.AssetKind != OptimizationModels.AssetKind.Texture &&
                 asset.AssetKind != OptimizationModels.AssetKind.Audio) ||
                asset.properties == null ||
                asset.properties.Count == 0)
            {
                return "Restore point contains an invalid asset entry.";
            }

            var propertyKeys = new HashSet<string>(StringComparer.Ordinal);

            for (int index = 0; index < asset.properties.Count; index++)
            {
                string propertyError = GetPropertyError(restorePoint, asset, asset.properties[index], propertyKeys);

                if (propertyError != null)
                {
                    return propertyError;
                }
            }

            return null;
        }

        private static string GetPropertyError(
            RestorePointState restorePoint,
            AssetState asset,
            PropertyState property,
            HashSet<string> propertyKeys)
        {
            if (property == null ||
                !propertyKeys.Add(property.property + "|" + property.scope + "|" + property.platformName) ||
                !Enum.IsDefined(typeof(OptimizationModels.ImporterProperty), property.property) ||
                property.Property == OptimizationModels.ImporterProperty.None ||
                !Enum.IsDefined(typeof(OptimizationModels.ImporterSettingScope), property.scope))
            {
                return "Restore point contains an invalid property entry.";
            }

            if (!TryValidateValue(property.Property, property.beforeValue, out string valueError) ||
                !TryValidateValue(property.Property, property.afterValue, out valueError))
            {
                return valueError;
            }

            bool textureProperty = IsTextureProperty(property.Property);
            bool textureAsset = asset.AssetKind == OptimizationModels.AssetKind.Texture;

            if (textureProperty != textureAsset ||
                ((property.Property == OptimizationModels.ImporterProperty.TextureReadable ||
                  IsAudioImporterProperty(property.Property)) &&
                 property.Scope != OptimizationModels.ImporterSettingScope.Default))
            {
                return "Restore point property does not match its asset or scope.";
            }

            bool namedScope = property.Scope == OptimizationModels.ImporterSettingScope.NamedPlatformOverride;
            if (namedScope != !string.IsNullOrEmpty(property.platformName) ||
                (namedScope && (!textureAsset ||
                                !OptimizationPlatformResolver.TryResolveImporterPlatform(property.platformName, out _))) ||
                (property.Property == OptimizationModels.ImporterProperty.TextureOverrideEnabled && !namedScope))
            {
                return "Restore point property has an invalid platform name.";
            }

            // The header check already guarantees a known platform group and a non-empty importer platform name,
            // so platform-override properties need no further platform validation here.
            return null;
        }
    }
}
