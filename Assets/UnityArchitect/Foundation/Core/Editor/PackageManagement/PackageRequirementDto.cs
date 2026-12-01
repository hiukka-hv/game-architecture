using System;

namespace UnityArchitect.Editor.PackageManagement
{
    [Serializable]
    internal sealed class PackageRequirementDto
    {
        public string packageName = string.Empty;
        public string displayName = string.Empty;
        public string recommendedVersion = string.Empty;
        public string source = string.Empty;
        public string installIdentifier = string.Empty;
        public string localArchivePath = string.Empty;
        public string compatibilityGroup = string.Empty;
        public string releasePageUrl = string.Empty;
    }
}
