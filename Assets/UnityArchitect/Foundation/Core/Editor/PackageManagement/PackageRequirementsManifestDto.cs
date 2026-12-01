using System;

namespace UnityArchitect.Editor.PackageManagement
{
    [Serializable]
    internal sealed class PackageRequirementsManifestDto
    {
        public int schemaVersion = 0;
        public string moduleId = string.Empty;
        public string displayName = string.Empty;
        public string description = string.Empty;
        public PackageRequirementDto[] packages = Array.Empty<PackageRequirementDto>();
        public ScopedRegistryRequirementDto[] scopedRegistries = Array.Empty<ScopedRegistryRequirementDto>();
    }
}
