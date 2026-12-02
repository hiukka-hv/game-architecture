using System;

namespace UnityArchitect.Editor.PackageManagement
{
    internal readonly struct UnityArchitectQueuedPackage
    {
        public string Name { get; }
        public string DisplayName { get; }
        public string Version { get; }
        public string Identifier { get; }
        public UnityArchitectPackageSource Source { get; }

        public UnityArchitectQueuedPackage(
            string name,
            string displayName,
            string version,
            string identifier,
            UnityArchitectPackageSource source)
        {
            if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(displayName) ||
                string.IsNullOrWhiteSpace(version) || string.IsNullOrWhiteSpace(identifier))
            {
                throw new ArgumentException("Queued package fields must not be empty.");
            }

            if (!Enum.IsDefined(typeof(UnityArchitectPackageSource), source))
            {
                throw new ArgumentOutOfRangeException(nameof(source));
            }

            Name = name;
            DisplayName = displayName;
            Version = version;
            Identifier = identifier;
            Source = source;
        }
    }
}
