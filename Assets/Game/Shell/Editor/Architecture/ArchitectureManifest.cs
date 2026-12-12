using System;
using UnityEditor;
using UnityEngine;

namespace Game.Editor
{
    [Serializable]
    internal sealed class ArchitectureManifest
    {
        public const int CurrentSchemaVersion = 4;

        [SerializeField]
        private int schemaVersion;

        [SerializeField]
        private string generatedAtUtc;

        [SerializeField]
        private string unityVersion;

        [SerializeField]
        private string activeBuildTarget;

        [SerializeField]
        private string projectFingerprint;

        [SerializeField]
        private ArchitectureAssemblyInfo[] assemblies;

        [SerializeField]
        private ArchitectureModuleInfo[] modules;

        [SerializeField]
        private ArchitectureTypeInfo[] typeIndex;

        [SerializeField]
        private ArchitectureSceneCatalogInfo[] sceneCatalogs;

        [SerializeField]
        private ArchitectureGameFlowPipelineInfo[] gameFlowPipelines;

        [SerializeField]
        private ArchitectureValidationResult[] validation;

        public int SchemaVersion => schemaVersion;
        public string ProjectFingerprint => projectFingerprint;

        public ArchitectureManifest(
            ArchitectureAssemblyInfo[] assemblies,
            ArchitectureModuleInfo[] modules,
            ArchitectureTypeInfo[] typeIndex,
            ArchitectureSceneCatalogInfo[] sceneCatalogs,
            ArchitectureGameFlowPipelineInfo[] gameFlowPipelines,
            ArchitectureValidationResult[] validation,
            string projectFingerprint)
        {
            schemaVersion = CurrentSchemaVersion;
            generatedAtUtc = DateTime.UtcNow.ToString("O");
            unityVersion = Application.unityVersion;
            activeBuildTarget =
                EditorUserBuildSettings.activeBuildTarget.ToString();
            this.projectFingerprint = projectFingerprint;
            this.assemblies = assemblies ?? Array.Empty<ArchitectureAssemblyInfo>();
            this.modules = modules ?? Array.Empty<ArchitectureModuleInfo>();
            this.typeIndex =
                typeIndex ?? Array.Empty<ArchitectureTypeInfo>();
            this.sceneCatalogs =
                sceneCatalogs ?? Array.Empty<ArchitectureSceneCatalogInfo>();
            this.gameFlowPipelines =
                gameFlowPipelines ??
                Array.Empty<ArchitectureGameFlowPipelineInfo>();
            this.validation =
                validation ?? Array.Empty<ArchitectureValidationResult>();
        }
    }
}
