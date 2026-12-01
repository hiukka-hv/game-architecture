using System;

namespace UnityArchitect.Editor.PackageManagement
{
    [Serializable]
    internal sealed class ScopedRegistryRequirementDto
    {
        public string name = string.Empty;
        public string url = string.Empty;
        public string[] scopes = Array.Empty<string>();
    }
}
