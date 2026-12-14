using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Editor.PackageManagement
{
    internal static class UnityArchitectPackageInstallationQueue
    {
        private const int SchemaVersion = 1;
        private const string QueueKey = "UnityArchitect.PackageSetup.Queue";
        private const string RejectedQueueKey = "UnityArchitect.PackageSetup.RejectedQueue";

        public static bool HasPending => !string.IsNullOrEmpty(SessionState.GetString(QueueKey, string.Empty));

        public static bool TryRead(out List<UnityArchitectQueuedPackage> queue, out string error)
        {
            string serialized = SessionState.GetString(QueueKey, string.Empty);
            if (string.IsNullOrEmpty(serialized))
            {
                queue = new List<UnityArchitectQueuedPackage>();
                error = string.Empty;
                return true;
            }

            try
            {
                UnityArchitectPackageCatalog.Refresh();
                queue = Deserialize(serialized, UnityArchitectPackageCatalog.Modules, UnityArchitectPackageCatalog.Issues);
                if (!IsJson(serialized))
                {
                    Write(queue);
                }

                error = string.Empty;
                return true;
            }
            catch (Exception exception)
            {
                queue = new List<UnityArchitectQueuedPackage>();
                error = exception.Message;
                return false;
            }
        }

        public static void Write(List<UnityArchitectQueuedPackage> queue)
        {
            if (queue == null || queue.Count == 0)
            {
                Clear();
                return;
            }

            SessionState.SetString(QueueKey, Serialize(queue));
        }

        internal static string Serialize(IReadOnlyList<UnityArchitectQueuedPackage> queue)
        {
            ValidateUniqueNames(queue);
            var payload = new QueueDto { schemaVersion = SchemaVersion, packages = new PackageDto[queue.Count] };
            for (int index = 0; index < queue.Count; index++)
            {
                UnityArchitectQueuedPackage package = queue[index];
                payload.packages[index] = new PackageDto
                {
                    name = package.Name,
                    displayName = package.DisplayName,
                    version = package.Version,
                    identifier = package.Identifier,
                    source = package.Source.ToString()
                };
            }

            return JsonUtility.ToJson(payload);
        }

        internal static List<UnityArchitectQueuedPackage> Deserialize(string serialized,
            IReadOnlyList<UnityArchitectModulePackages> modules, IReadOnlyList<string> issues)
        {
            if (string.IsNullOrEmpty(serialized))
            {
                return new List<UnityArchitectQueuedPackage>();
            }

            if (issues.Count > 0)
            {
                throw new InvalidOperationException("Cannot continue installation while package requirements have conflicts.");
            }

            List<UnityArchitectQueuedPackage> queue = IsJson(serialized) ? ReadJson(serialized) : ReadLegacy(serialized, modules);
            ValidateUniqueNames(queue);
            ValidateCurrentRequirements(queue, modules);
            return queue;
        }

        private static bool IsJson(string serialized)
        {
            return serialized.TrimStart().StartsWith("{", StringComparison.Ordinal);
        }

        public static void Clear()
        {
            SessionState.EraseString(QueueKey);
        }

        // Preserve rejected data for diagnosis, but never resume it automatically.
        public static void Reject()
        {
            SessionState.SetString(RejectedQueueKey, SessionState.GetString(QueueKey, string.Empty));
            Clear();
        }

        private static List<UnityArchitectQueuedPackage> ReadJson(string serialized)
        {
            QueueDto payload = JsonUtility.FromJson<QueueDto>(serialized);
            if (payload == null || payload.schemaVersion != SchemaVersion || payload.packages == null)
            {
                throw new InvalidOperationException("Invalid or unsupported installation queue schema.");
            }

            var queue = new List<UnityArchitectQueuedPackage>(payload.packages.Length);
            foreach (PackageDto entry in payload.packages)
            {
                if (entry == null || !Enum.TryParse(entry.source, false, out UnityArchitectPackageSource source) ||
                    !Enum.IsDefined(typeof(UnityArchitectPackageSource), source) ||
                    !string.Equals(entry.source, source.ToString(), StringComparison.Ordinal))
                {
                    throw new InvalidOperationException("Installation queue contains an invalid package source.");
                }

                queue.Add(new UnityArchitectQueuedPackage(entry.name, entry.displayName, entry.version, entry.identifier, source));
            }

            return queue;
        }

        private static List<UnityArchitectQueuedPackage> ReadLegacy(string serialized, IReadOnlyList<UnityArchitectModulePackages> modules)
        {
            var queue = new List<UnityArchitectQueuedPackage>();
            string[] lines = serialized.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string line in lines)
            {
                string[] fields = line.Split('\t');
                if (fields.Length != 4)
                {
                    throw new InvalidOperationException("Invalid legacy installation queue record.");
                }

                UnityArchitectPackageSource source = ResolveLegacySource(fields[0], fields[2], fields[3], modules);
                queue.Add(new UnityArchitectQueuedPackage(fields[0], fields[1], fields[2], fields[3], source));
            }

            if (queue.Count == 0)
            {
                throw new InvalidOperationException("Legacy installation queue contains no valid records.");
            }

            return queue;
        }

        private static UnityArchitectPackageSource ResolveLegacySource(
            string name,
            string version,
            string identifier,
            IReadOnlyList<UnityArchitectModulePackages> modules)
        {
            UnityArchitectPackageSource? result = null;
            foreach (UnityArchitectModulePackages module in modules)
            {
                foreach (UnityArchitectPackageRequirement requirement in module.Requirements)
                {
                    if (!string.Equals(requirement.PackageName, name, StringComparison.Ordinal) ||
                        !string.Equals(requirement.Version, version, StringComparison.Ordinal) ||
                        !string.Equals(requirement.InstallIdentifier, identifier, StringComparison.Ordinal))
                    {
                        continue;
                    }

                    if (result.HasValue && result.Value != requirement.Source)
                    {
                        throw new InvalidOperationException($"Legacy queue source for '{name}' is ambiguous.");
                    }

                    result = requirement.Source;
                }
            }

            return result ?? throw new InvalidOperationException(
                $"Legacy queue source for '{name}' cannot be resolved from current requirements.");
        }

        private static void ValidateCurrentRequirements(
            IReadOnlyList<UnityArchitectQueuedPackage> queue,
            IReadOnlyList<UnityArchitectModulePackages> modules)
        {
            foreach (UnityArchitectQueuedPackage package in queue)
            {
                bool matched = false;
                foreach (UnityArchitectModulePackages module in modules)
                {
                    foreach (UnityArchitectPackageRequirement requirement in module.Requirements)
                    {
                        if (Matches(package, requirement))
                        {
                            matched = true;
                            break;
                        }
                    }

                    if (matched)
                    {
                        break;
                    }
                }

                if (!matched)
                {
                    throw new InvalidOperationException(
                        $"Queued package '{package.Name}' no longer matches current requirements. " +
                        "Review the new recommendation before installing.");
                }
            }
        }

        internal static bool Matches(UnityArchitectQueuedPackage package, UnityArchitectPackageRequirement requirement)
        {
            return package.Source == requirement.Source &&
                   string.Equals(package.Name, requirement.PackageName, StringComparison.Ordinal) &&
                   string.Equals(package.Version, requirement.Version, StringComparison.Ordinal) &&
                   string.Equals(package.Identifier, requirement.InstallIdentifier, StringComparison.Ordinal);
        }

        private static void ValidateUniqueNames(IReadOnlyList<UnityArchitectQueuedPackage> queue)
        {
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (UnityArchitectQueuedPackage package in queue)
            {
                if (!names.Add(package.Name))
                {
                    throw new InvalidOperationException($"Installation queue contains duplicate package '{package.Name}'.");
                }
            }
        }

        [Serializable]
        private sealed class QueueDto
        {
            public int schemaVersion;
            public PackageDto[] packages;
        }

        [Serializable]
        private sealed class PackageDto
        {
            public string name;
            public string displayName;
            public string version;
            public string identifier;
            public string source;
        }
    }
}
