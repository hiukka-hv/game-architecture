namespace UnityArchitect.Editor.PackageManagement.Tests
{
    internal static class PackageTestFixture
    {
        public const string PackageName = "com.example.fixture";
        public const string RecommendedVersion = "2.0.0";
        public const string ManifestPath = "Assets/Tests/fixture/package-requirements.json";

        public static PackageRequirementDto Package(string version = RecommendedVersion, string source = "Registry",
            string identifier = null, string name = PackageName, string archivePath = "", string group = "")
        {
            return new PackageRequirementDto
            {
                packageName = name,
                displayName = name,
                recommendedVersion = version,
                source = source,
                installIdentifier = identifier ?? name + "@" + version,
                localArchivePath = archivePath,
                compatibilityGroup = group
            };
        }

        public static UnityArchitectModulePackages Module(string id, params PackageRequirementDto[] packages)
        {
            return new UnityArchitectModulePackages(new PackageRequirementsManifestDto
            {
                schemaVersion = 2,
                moduleId = id,
                displayName = id,
                packages = packages
            }, ManifestPath);
        }

        public static UnityArchitectPackageRequirement Requirement(PackageRequirementDto dto)
        {
            return new UnityArchitectPackageRequirement(dto, ManifestPath);
        }

        public static UnityArchitectQueuedPackage QueueEntry(UnityArchitectPackageRequirement requirement, string displayName = null)
        {
            return new UnityArchitectQueuedPackage(requirement.PackageName, displayName ?? requirement.DisplayName,
                requirement.Version, requirement.InstallIdentifier, requirement.Source);
        }
    }
}
