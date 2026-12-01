using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEditor;
using UnityEngine;
using UnityArchitect.GameFlow;
using UnityArchitect.GameFlow.Scene;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Platforms.Unity.Scene.Editor;

namespace Game.Editor
{
    internal static class ArchitectureSceneFlowCollector
    {
        private static readonly HashSet<string> BaseStepProperties =
            new HashSet<string>(StringComparer.Ordinal)
            {
                "m_Script",
                "failureMode",
                "maxRetryCount",
                "retryDelaySeconds",
                "timeoutSeconds",
                "progressWeight"
            };

        public static ArchitectureSceneCatalogInfo[] CollectSceneCatalogs()
        {
            string[] guids = AssetDatabase.FindAssets("t:SceneCatalog");
            Array.Sort(guids, StringComparer.Ordinal);

            List<ArchitectureSceneCatalogInfo> result =
                new List<ArchitectureSceneCatalogInfo>(guids.Length);

            for (int catalogIndex = 0;
                 catalogIndex < guids.Length;
                 catalogIndex++)
            {
                SceneCatalog catalog =
                    AssetDatabase.LoadAssetAtPath<
                        SceneCatalog>(
                        AssetDatabase.GUIDToAssetPath(
                            guids[catalogIndex]));

                if (catalog == null)
                {
                    continue;
                }

                ArchitectureSceneInfo[] scenes =
                    new ArchitectureSceneInfo[catalog.Scenes.Count];

                for (int sceneIndex = 0;
                     sceneIndex < catalog.Scenes.Count;
                     sceneIndex++)
                {
                    scenes[sceneIndex] =
                        CollectScene(
                            sceneIndex,
                            catalog.Scenes[sceneIndex]);
                }

                result.Add(
                    new ArchitectureSceneCatalogInfo(
                        catalog,
                        scenes));
            }

            return result.ToArray();
        }

        public static ArchitectureGameFlowPipelineInfo[]
            CollectGameFlowPipelines()
        {
            string[] guids =
                AssetDatabase.FindAssets("t:GameFlowPipelineConfig");
            Array.Sort(guids, StringComparer.Ordinal);

            List<ArchitectureGameFlowPipelineInfo> result =
                new List<ArchitectureGameFlowPipelineInfo>(
                    guids.Length);

            for (int pipelineIndex = 0;
                 pipelineIndex < guids.Length;
                 pipelineIndex++)
            {
                GameFlowPipelineConfig pipeline =
                    AssetDatabase.LoadAssetAtPath<
                        GameFlowPipelineConfig>(
                        AssetDatabase.GUIDToAssetPath(
                            guids[pipelineIndex]));

                if (pipeline == null)
                {
                    continue;
                }

                ArchitectureGameFlowPhaseInfo[] phases =
                    new ArchitectureGameFlowPhaseInfo[
                        pipeline.Phases.Count];

                for (int phaseIndex = 0;
                     phaseIndex < pipeline.Phases.Count;
                     phaseIndex++)
                {
                    GameFlowPhase phase =
                        pipeline.Phases[phaseIndex];

                    if (phase == null)
                    {
                        continue;
                    }

                    ArchitectureGameFlowStepInfo[] steps =
                        new ArchitectureGameFlowStepInfo[
                            phase.Steps.Count];

                    for (int stepIndex = 0;
                         stepIndex < phase.Steps.Count;
                         stepIndex++)
                    {
                        steps[stepIndex] =
                            CollectStep(
                                stepIndex,
                                phase.Steps[stepIndex]);
                    }

                    phases[phaseIndex] =
                        new ArchitectureGameFlowPhaseInfo(
                            phaseIndex,
                            phase,
                            RemoveNullSteps(steps));
                }

                result.Add(
                    new ArchitectureGameFlowPipelineInfo(
                        pipeline,
                        RemoveNullPhases(phases)));
            }

            return result.ToArray();
        }

        private static ArchitectureSceneInfo CollectScene(
            int index,
            GameScene scene)
        {
            bool resolved =
                SceneCatalogEditorUtility.TryResolveScene(
                    scene,
                    out SceneAsset sceneAsset,
                    out string scenePath,
                    out string groupName,
                    out string error);

            string detectedScope = "Unknown";
            string[] installers = Array.Empty<string>();
            string[] scripts = Array.Empty<string>();

            if (resolved)
            {
                CollectSceneScriptEvidence(
                    scenePath,
                    out detectedScope,
                    out installers,
                    out scripts);
            }

            return new ArchitectureSceneInfo(
                index,
                scene,
                resolved,
                sceneAsset,
                groupName,
                error,
                detectedScope,
                installers,
                scripts);
        }

        private static void CollectSceneScriptEvidence(
            string scenePath,
            out string detectedScope,
            out string[] installers,
            out string[] scripts)
        {
            string[] dependencies =
                AssetDatabase.GetDependencies(scenePath, false);
            SortedSet<string> scriptTypes =
                new SortedSet<string>(StringComparer.Ordinal);
            SortedSet<string> installerTypes =
                new SortedSet<string>(StringComparer.Ordinal);
            SortedSet<string> scopeTypes =
                new SortedSet<string>(StringComparer.Ordinal);

            for (int index = 0; index < dependencies.Length; index++)
            {
                if (!dependencies[index].EndsWith(
                        ".cs",
                        StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                MonoScript script =
                    AssetDatabase.LoadAssetAtPath<MonoScript>(
                        dependencies[index]);
                Type type = script?.GetClass();
                if (type == null)
                {
                    continue;
                }

                scriptTypes.Add(type.FullName);

                if (typeof(UnitySceneServiceInstaller)
                    .IsAssignableFrom(type))
                {
                    installerTypes.Add(type.FullName);
                }

                if (typeof(UnitySceneServiceScope)
                    .IsAssignableFrom(type))
                {
                    scopeTypes.Add(type.FullName);
                }
            }

            scripts = ToArray(scriptTypes);
            installers = ToArray(installerTypes);

            if (scopeTypes.Count == 0)
            {
                detectedScope = "None";
            }
            else if (scopeTypes.Count == 1)
            {
                detectedScope = "Unknown";

                foreach (string scopeType in scopeTypes)
                {
                    detectedScope = scopeType;
                }
            }
            else
            {
                detectedScope =
                    "Multiple references: " +
                    string.Join(", ", scopeTypes);
            }
        }

        private static ArchitectureGameFlowStepInfo CollectStep(
            int index,
            GameFlowStep step)
        {
            if (step == null)
            {
                return null;
            }

            using (SerializedObject serializedStep =
                   new SerializedObject(step))
            {
                SerializedProperty failureMode =
                    serializedStep.FindProperty("failureMode");
                SerializedProperty maxRetryCount =
                    serializedStep.FindProperty("maxRetryCount");
                SerializedProperty retryDelaySeconds =
                    serializedStep.FindProperty("retryDelaySeconds");
                SerializedProperty timeoutSeconds =
                    serializedStep.FindProperty("timeoutSeconds");
                SerializedProperty progressWeight =
                    serializedStep.FindProperty("progressWeight");

                List<ArchitectureSerializedParameter> parameters =
                    new List<ArchitectureSerializedParameter>();
                SortedSet<string> referencedSceneIds =
                    new SortedSet<string>(StringComparer.Ordinal);

                SerializedProperty iterator =
                    serializedStep.GetIterator();
                bool enterChildren = true;

                while (iterator.NextVisible(enterChildren))
                {
                    enterChildren = false;

                    if (BaseStepProperties.Contains(
                            iterator.propertyPath))
                    {
                        continue;
                    }

                    ArchitectureSerializedParameter parameter =
                        CreateParameter(
                            iterator,
                            referencedSceneIds);

                    if (parameter != null)
                    {
                        parameters.Add(parameter);
                    }
                }

                return new ArchitectureGameFlowStepInfo(
                    index,
                    step,
                    GetEnumName(failureMode),
                    maxRetryCount?.intValue ?? 0,
                    retryDelaySeconds?.floatValue ?? 0f,
                    timeoutSeconds?.floatValue ?? 0f,
                    progressWeight?.floatValue ?? 0f,
                    ToArray(referencedSceneIds),
                    parameters.ToArray());
            }
        }

        private static ArchitectureSerializedParameter CreateParameter(
            SerializedProperty property,
            ISet<string> referencedSceneIds)
        {
            if (IsSensitive(property.propertyPath))
            {
                return new ArchitectureSerializedParameter(
                    property.propertyPath,
                    property.propertyType.ToString(),
                    "<redacted>");
            }

            switch (property.propertyType)
            {
                case SerializedPropertyType.Integer:
                    return new ArchitectureSerializedParameter(
                        property.propertyPath,
                        "Integer",
                        property.longValue.ToString(
                            CultureInfo.InvariantCulture));

                case SerializedPropertyType.Boolean:
                    return new ArchitectureSerializedParameter(
                        property.propertyPath,
                        "Boolean",
                        property.boolValue.ToString());

                case SerializedPropertyType.Float:
                    return new ArchitectureSerializedParameter(
                        property.propertyPath,
                        "Float",
                        property.doubleValue.ToString(
                            CultureInfo.InvariantCulture));

                case SerializedPropertyType.String:
                    return new ArchitectureSerializedParameter(
                        property.propertyPath,
                        "String",
                        property.stringValue);

                case SerializedPropertyType.Enum:
                    return new ArchitectureSerializedParameter(
                        property.propertyPath,
                        "Enum",
                        GetEnumName(property));

                case SerializedPropertyType.ObjectReference:
                    UnityEngine.Object referencedAsset =
                        property.objectReferenceValue;

                    if (referencedAsset is GameScene scene)
                    {
                        referencedSceneIds.Add(scene.Id);
                    }

                    return new ArchitectureSerializedParameter(
                        property.propertyPath,
                        "AssetReference",
                        referencedAsset == null
                            ? "<null>"
                            : referencedAsset.name,
                        referencedAsset);

                default:
                    return null;
            }
        }

        private static string GetEnumName(
            SerializedProperty property)
        {
            if (property == null ||
                property.propertyType != SerializedPropertyType.Enum)
            {
                return "Unknown";
            }

            int index = property.enumValueIndex;
            string[] names = property.enumNames;

            return index >= 0 && index < names.Length
                ? names[index]
                : index.ToString(CultureInfo.InvariantCulture);
        }

        private static bool IsSensitive(string propertyPath)
        {
            string normalized =
                propertyPath
                    .Replace("_", string.Empty)
                    .ToLowerInvariant();

            return normalized.Contains("password") ||
                   normalized.Contains("secret") ||
                   normalized.Contains("token") ||
                   normalized.Contains("credential") ||
                   normalized.Contains("apikey");
        }

        private static string[] ToArray(
            IEnumerable<string> source)
        {
            List<string> result = new List<string>(source);
            return result.ToArray();
        }

        private static ArchitectureGameFlowStepInfo[] RemoveNullSteps(
            IReadOnlyList<ArchitectureGameFlowStepInfo> source)
        {
            List<ArchitectureGameFlowStepInfo> result =
                new List<ArchitectureGameFlowStepInfo>();

            for (int index = 0; index < source.Count; index++)
            {
                if (source[index] != null)
                {
                    result.Add(source[index]);
                }
            }

            return result.ToArray();
        }

        private static ArchitectureGameFlowPhaseInfo[] RemoveNullPhases(
            IReadOnlyList<ArchitectureGameFlowPhaseInfo> source)
        {
            List<ArchitectureGameFlowPhaseInfo> result =
                new List<ArchitectureGameFlowPhaseInfo>();

            for (int index = 0; index < source.Count; index++)
            {
                if (source[index] != null)
                {
                    result.Add(source[index]);
                }
            }

            return result.ToArray();
        }
    }
}
