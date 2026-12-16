using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor
{
    internal sealed partial class OptimizationImporterGateway
    {
        internal static bool TryValidateWriteProperty(
            AssetImporter importer,
            OptimizationModels.ImporterProperty property,
            OptimizationModels.ImporterSettingScope scope,
            PlatformState platform,
            ValueState value,
            out string error)
        {
            error = string.Empty;
            if (!TryValidatePropertyRequest(
                    importer,
                    property,
                    scope,
                    platform,
                    out error) ||
                !TryValidateValue(property, value, out error))
            {
                return false;
            }

            if (property != OptimizationModels.ImporterProperty.TextureFormat)
            {
                return true;
            }

            var textureImporter = importer as TextureImporter;
            if (textureImporter == null ||
                !TextureImporter.IsPlatformTextureFormatValid(
                    textureImporter.textureType,
                    (BuildTarget)platform.buildTarget,
                    (TextureImporterFormat)value.integerValue))
            {
                error = $"Texture format {(TextureImporterFormat)value.integerValue} " +
                        "is not valid for the captured target.";
                return false;
            }

            return true;
        }

        internal bool TryWriteAsset(
            AssetState state,
            PlatformState platform,
            StoredValueSelection selection,
            bool requireCapturedPath,
            string undoName,
            out string resolvedPath,
            out string error)
        {
            resolvedPath = string.Empty;
            error = string.Empty;
            if (state == null)
            {
                error = "Cannot write a null importer state.";
                return false;
            }

            if (!TryResolveImporter(
                    state.assetGuid,
                    state.assetPath,
                    requireCapturedPath,
                    state.AssetKind,
                    out ResolvedImporter resolved,
                    out error))
            {
                return false;
            }

            resolvedPath = resolved.Path;

            try
            {
                if (!string.IsNullOrEmpty(undoName))
                {
                    Undo.RegisterCompleteObjectUndo(
                        resolved.Importer,
                        undoName);
                }

                if (!TryWriteProperties(resolved, state, platform, selection, out error))
                {
                    return false;
                }

                EditorUtility.SetDirty(resolved.Importer);
                AssetDatabase.WriteImportSettingsIfDirty(resolved.Path);
                AssetDatabase.ImportAsset(
                    resolved.Path,
                    ImportAssetOptions.ForceUpdate |
                    ImportAssetOptions.ForceSynchronousImport);
                return true;
            }
            catch (Exception exception)
            {
                error = $"Could not import {resolved.Path}: " +
                        exception.Message;
                return false;
            }
        }

        private bool TryWriteProperties(
            ResolvedImporter resolved,
            AssetState state,
            PlatformState platform,
            StoredValueSelection selection,
            out string error)
        {
            error = string.Empty;
            var handledPropertyIndexes = new HashSet<int>();
            if (!TryWriteOverrideStates(resolved, state, platform, selection, handledPropertyIndexes, out error))
            {
                return false;
            }

            for (int index = 0; index < state.properties.Count; index++)
            {
                if (handledPropertyIndexes.Contains(index))
                {
                    continue;
                }

                PropertyState propertyState = state.properties[index];
                if (TryFindAudioSampleRatePair(
                        state.properties,
                        index,
                        out int sampleRateSettingIndex,
                        out int sampleRateOverrideIndex))
                {
                    PropertyState sampleRateSetting =
                        state.properties[sampleRateSettingIndex];
                    PropertyState sampleRateOverride =
                        state.properties[sampleRateOverrideIndex];
                    if (!TryWriteAudioSampleRatePair(
                            resolved.Importer,
                            sampleRateSetting.Scope,
                            platform,
                            SelectValue(sampleRateSetting, selection),
                            SelectValue(sampleRateOverride, selection),
                            out error))
                    {
                        error = $"{resolved.Path}: {error}";
                        return false;
                    }

                    handledPropertyIndexes.Add(sampleRateSettingIndex);
                    handledPropertyIndexes.Add(sampleRateOverrideIndex);
                    continue;
                }

                if (!TryWriteProperty(
                        resolved.Importer,
                        propertyState.Property,
                        propertyState.Scope,
                        ResolvePropertyPlatform(platform, propertyState),
                        SelectValue(propertyState, selection),
                        out error))
                {
                    error = $"{resolved.Path}: {error}";
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Writes named texture override on/off states before their values, so values land on an
        /// override that already has its final state.
        /// </summary>
        private static bool TryWriteOverrideStates(
            ResolvedImporter resolved,
            AssetState state,
            PlatformState platform,
            StoredValueSelection selection,
            HashSet<int> handledPropertyIndexes,
            out string error)
        {
            error = string.Empty;
            for (int index = 0; index < state.properties.Count; index++)
            {
                PropertyState propertyState = state.properties[index];
                if (propertyState.Property != OptimizationModels.ImporterProperty.TextureOverrideEnabled)
                {
                    continue;
                }

                if (!TryWriteProperty(
                        resolved.Importer,
                        propertyState.Property,
                        propertyState.Scope,
                        ResolvePropertyPlatform(platform, propertyState),
                        SelectValue(propertyState, selection),
                        out error))
                {
                    error = $"{resolved.Path}: {error}";
                    return false;
                }

                handledPropertyIndexes.Add(index);
            }

            return true;
        }

        private static ValueState SelectValue(PropertyState property, StoredValueSelection selection)
        {
            return selection == StoredValueSelection.Before
                ? property.beforeValue
                : property.afterValue;
        }

        internal bool TryVerifyAsset(
            AssetState state,
            PlatformState platform,
            StoredValueSelection selection,
            bool requireCapturedPath,
            string expectedFingerprint,
            out string actualFingerprint,
            out string error)
        {
            actualFingerprint = string.Empty;
            error = string.Empty;
            if (state == null)
            {
                error = "Cannot verify a null importer state.";
                return false;
            }

            if (!TryResolveImporter(
                    state.assetGuid,
                    state.assetPath,
                    requireCapturedPath,
                    state.AssetKind,
                    out ResolvedImporter resolved,
                    out error) ||
                !TryVerifyProperties(resolved, state, platform, selection, out error) ||
                !TryGetAssetFingerprint(
                    resolved.Path,
                    out actualFingerprint,
                    out error))
            {
                return false;
            }

            if (!string.IsNullOrEmpty(expectedFingerprint) &&
                !string.Equals(
                    actualFingerprint,
                    expectedFingerprint,
                    StringComparison.Ordinal))
            {
                error = $"Asset fingerprint verification failed for " +
                        $"{resolved.Path}.";
                return false;
            }

            return true;
        }

        private bool TryVerifyProperties(
            ResolvedImporter resolved,
            AssetState state,
            PlatformState platform,
            StoredValueSelection selection,
            out string error)
        {
            error = string.Empty;
            for (int index = 0; index < state.properties.Count; index++)
            {
                PropertyState propertyState = state.properties[index];
                ValueState selected = SelectValue(propertyState, selection);
                if (!TryReadProperty(
                        resolved.Importer,
                        propertyState.Property,
                        propertyState.Scope,
                        ResolvePropertyPlatform(platform, propertyState),
                        out OptimizationModels.OptimizationPropertyValue
                            actual,
                        out error))
                {
                    error = $"{resolved.Path}: {error}";
                    return false;
                }

                if (selected == null || !selected.Matches(actual))
                {
                    error = $"Verification failed for {resolved.Path} / " +
                            $"{propertyState.Property} " +
                            $"({propertyState.Scope}).";
                    return false;
                }
            }

            return true;
        }

        private static bool TryWriteProperty(
            AssetImporter importer,
            OptimizationModels.ImporterProperty property,
            OptimizationModels.ImporterSettingScope scope,
            PlatformState platform,
            ValueState value,
            out string error)
        {
            if (!TryValidateWriteProperty(importer, property, scope, platform, value, out error))
            {
                return false;
            }

            try
            {
                if (importer is TextureImporter textureImporter)
                {
                    return TryWriteTextureProperty(textureImporter, property, scope, platform, value, out error);
                }

                if (importer is AudioImporter audioImporter)
                {
                    return TryWriteAudioProperty(audioImporter, property, scope, platform, value, out error);
                }

                error = "Unsupported importer type.";
                return false;
            }
            catch (Exception exception)
            {
                error = $"Could not write importer property {property}: {exception.Message}";
                return false;
            }
        }
    }
}
