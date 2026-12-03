using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace UnityArchitect.Editor.PackageManagement
{
    /// <summary>
    /// Inspects and atomically updates the scopedRegistries section of the project's Packages/manifest.json.
    /// </summary>
    internal static class UnityArchitectScopedRegistryManifest
    {
        private const string ManifestRelativePath = "Packages/manifest.json";

        public static UnityArchitectScopedRegistryStatus Inspect(UnityArchitectScopedRegistryRequirement requirement)
        {
            return Inspect(GetManifestPath(), requirement);
        }

        internal static UnityArchitectScopedRegistryStatus Inspect(string manifestPath, UnityArchitectScopedRegistryRequirement requirement)
        {
            if (requirement == null)
            {
                throw new ArgumentNullException(nameof(requirement));
            }

            try
            {
                JObject manifest = ReadManifest(manifestPath, out _);
                return Inspect(manifest, requirement);
            }
            catch (Exception exception)
            {
                return new UnityArchitectScopedRegistryStatus(
                    UnityArchitectScopedRegistryState.InvalidManifest,
                    $"Cannot inspect {ManifestRelativePath}: " +
                    exception.Message);
            }
        }

        public static bool TryBuildConfirmation(IReadOnlyList<UnityArchitectScopedRegistryRequirement> registries, out string confirmation,
            out byte[] reviewedBytes, out string error)
        {
            return TryBuildConfirmation(GetManifestPath(), registries, out confirmation, out reviewedBytes, out error);
        }

        internal static bool TryBuildConfirmation(string manifestPath, IReadOnlyList<UnityArchitectScopedRegistryRequirement> registries,
            out string confirmation, out byte[] reviewedBytes, out string error)
        {
            confirmation = string.Empty;
            reviewedBytes = null;
            error = string.Empty;
            if (registries == null)
            {
                throw new ArgumentNullException(nameof(registries));
            }

            if (registries.Count == 0)
            {
                return true;
            }

            try
            {
                JObject manifest = ReadManifest(manifestPath, out reviewedBytes);
                string before = manifest["scopedRegistries"]?.ToString(Formatting.Indented) ?? "(not configured)";
                if (!TryApplyRequirements(manifest, registries, out bool requiresWrite, out error))
                {
                    return false;
                }

                if (requiresWrite)
                {
                    string after = manifest["scopedRegistries"].ToString(Formatting.Indented);
                    confirmation = $"Package Setup will update {ManifestRelativePath}.\n\nBefore:\n{before}\n\n" +
                        $"After:\n{after}\n\nExisting dependencies are preserved.";
                }

                return true;
            }
            catch (Exception exception)
            {
                error = exception.Message;
                return false;
            }
        }

        public static bool TryEnsure(
            IReadOnlyList<UnityArchitectScopedRegistryRequirement> registries,
            byte[] reviewedBytes,
            out bool changed,
            out string error)
        {
            return TryEnsure(GetManifestPath(), registries, reviewedBytes, out changed, out error);
        }

        internal static bool TryEnsure(string manifestPath, IReadOnlyList<UnityArchitectScopedRegistryRequirement> registries,
            byte[] reviewedBytes, out bool changed, out string error)
        {
            changed = false;
            error = string.Empty;
            if (registries == null)
            {
                throw new ArgumentNullException(nameof(registries));
            }

            if (registries.Count == 0)
            {
                return true;
            }

            try
            {
                JObject manifest = ReadManifest(manifestPath, out byte[] originalBytes);
                if (reviewedBytes == null || !reviewedBytes.SequenceEqual(originalBytes))
                {
                    error = "Package manifest changed since review. Refresh and confirm registry setup again.";
                    return false;
                }

                if (!TryApplyRequirements(manifest, registries, out bool requiresWrite, out error))
                {
                    return false;
                }

                if (requiresWrite)
                {
                    WriteManifestAtomically(manifestPath, manifest, originalBytes);
                    changed = true;
                }

                return true;
            }
            catch (Exception exception)
            {
                error = exception.Message;
                return false;
            }
        }

        private static bool TryApplyRequirements(JObject manifest, IReadOnlyList<UnityArchitectScopedRegistryRequirement> registries,
            out bool changed, out string error)
        {
            changed = false;
            error = string.Empty;
            foreach (UnityArchitectScopedRegistryRequirement registry in registries)
            {
                UnityArchitectScopedRegistryStatus status = Inspect(manifest, registry);
                if (status.IsReady)
                {
                    continue;
                }

                if (!status.CanRepair)
                {
                    error = status.Message;
                    return false;
                }

                Apply(manifest, registry, status);
                changed = true;
            }

            return true;
        }

        private static UnityArchitectScopedRegistryStatus Inspect(JObject manifest, UnityArchitectScopedRegistryRequirement requirement)
        {
            JToken registryToken = manifest["scopedRegistries"];
            if (registryToken != null && registryToken.Type != JTokenType.Array)
            {
                return new UnityArchitectScopedRegistryStatus(
                    UnityArchitectScopedRegistryState.InvalidManifest,
                    $"'{ManifestRelativePath}' field 'scopedRegistries' " +
                    "must be an array.");
            }

            JArray registries = registryToken as JArray;
            if (registries == null)
            {
                return new UnityArchitectScopedRegistryStatus(
                    UnityArchitectScopedRegistryState.Missing,
                    $"Registry '{requirement.Name}' is not configured.",
                    requirement.Scopes);
            }

            UnityArchitectScopedRegistryStatus? entryError = FindRegistryByUrl(registries, requirement, out JObject matchingUrl);
            if (entryError.HasValue)
            {
                return entryError.Value;
            }

            if (matchingUrl == null)
            {
                return new UnityArchitectScopedRegistryStatus(
                    UnityArchitectScopedRegistryState.Missing,
                    $"Registry '{requirement.Name}' is not configured.",
                    requirement.Scopes);
            }

            return InspectScopes(matchingUrl, requirement);
        }

        private static UnityArchitectScopedRegistryStatus? FindRegistryByUrl(JArray registries,
            UnityArchitectScopedRegistryRequirement requirement, out JObject matchingUrl)
        {
            matchingUrl = null;
            var urls = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (JToken entry in registries)
            {
                if (!(entry is JObject existing))
                {
                    return new UnityArchitectScopedRegistryStatus(UnityArchitectScopedRegistryState.InvalidManifest,
                        $"'{ManifestRelativePath}' scoped registry entries must be objects.");
                }

                string name = ReadString(existing, "name");
                string url = NormalizeUrl(ReadString(existing, "url"));
                if (!(existing["scopes"] is JArray existingRegistryScopes) ||
                    existingRegistryScopes.Any(
                        scope => scope.Type != JTokenType.String || string.IsNullOrWhiteSpace(scope.Value<string>())))
                {
                    return new UnityArchitectScopedRegistryStatus(UnityArchitectScopedRegistryState.InvalidManifest,
                        $"Registry '{name}' has an invalid scopes field.");
                }

                if (names.TryGetValue(name, out string knownUrl) && !string.Equals(knownUrl, url, StringComparison.OrdinalIgnoreCase))
                {
                    return new UnityArchitectScopedRegistryStatus(UnityArchitectScopedRegistryState.Conflict,
                        $"Registry name '{name}' points to multiple URLs.");
                }

                if (!urls.Add(url))
                {
                    return new UnityArchitectScopedRegistryStatus(UnityArchitectScopedRegistryState.Conflict,
                        $"Registry URL '{url}' is configured more than once.");
                }

                names[name] = url;
                bool sameUrl = string.Equals(url, requirement.Url, StringComparison.OrdinalIgnoreCase);
                if (string.Equals(name, requirement.Name, StringComparison.OrdinalIgnoreCase) && !sameUrl)
                {
                    return new UnityArchitectScopedRegistryStatus(UnityArchitectScopedRegistryState.Conflict,
                        $"Registry name '{requirement.Name}' already points to '{url}', not '{requirement.Url}'.");
                }

                if (sameUrl)
                {
                    matchingUrl = existing;
                }
            }

            return null;
        }

        private static UnityArchitectScopedRegistryStatus InspectScopes(JObject matchingUrl,
            UnityArchitectScopedRegistryRequirement requirement)
        {
            JToken scopesToken = matchingUrl["scopes"];
            if (!(scopesToken is JArray scopes))
            {
                return new UnityArchitectScopedRegistryStatus(
                    UnityArchitectScopedRegistryState.InvalidManifest,
                    $"Registry '{requirement.Url}' has an invalid scopes " +
                    "field.");
            }

            var existingScopes = new HashSet<string>(StringComparer.Ordinal);
            for (int index = 0; index < scopes.Count; index++)
            {
                string scope = scopes[index]?.Value<string>()?.Trim();
                if (string.IsNullOrEmpty(scope))
                {
                    return new UnityArchitectScopedRegistryStatus(
                        UnityArchitectScopedRegistryState.InvalidManifest,
                        $"Registry '{requirement.Url}' contains an empty " +
                        "scope.");
                }

                existingScopes.Add(scope);
            }

            var missing = new List<string>();
            for (int index = 0; index < requirement.Scopes.Length; index++)
            {
                if (!existingScopes.Contains(requirement.Scopes[index]))
                {
                    missing.Add(requirement.Scopes[index]);
                }
            }

            return missing.Count == 0
                ? new UnityArchitectScopedRegistryStatus(
                    UnityArchitectScopedRegistryState.Ready,
                    $"Registry '{requirement.Name}' is ready.")
                : new UnityArchitectScopedRegistryStatus(
                    UnityArchitectScopedRegistryState.MissingScopes,
                    $"Registry '{requirement.Name}' is missing scopes: " +
                    string.Join(", ", missing),
                    missing.ToArray());
        }

        private static void Apply(
            JObject manifest,
            UnityArchitectScopedRegistryRequirement requirement,
            UnityArchitectScopedRegistryStatus status)
        {
            JArray registries = manifest["scopedRegistries"] as JArray;
            if (registries == null)
            {
                registries = new JArray();
                JProperty dependencies = manifest.Property("dependencies");
                if (dependencies == null)
                {
                    manifest.AddFirst(new JProperty("scopedRegistries", registries));
                }
                else
                {
                    dependencies.AddBeforeSelf(new JProperty("scopedRegistries", registries));
                }
            }

            if (status.State == UnityArchitectScopedRegistryState.Missing)
            {
                registries.Add(
                    new JObject(
                        new JProperty("name", requirement.Name),
                        new JProperty("url", requirement.Url + "/"),
                        new JProperty(
                            "scopes",
                            new JArray(requirement.Scopes))));
                return;
            }

            for (int index = 0; index < registries.Count; index++)
            {
                if (!(registries[index] is JObject existing) ||
                    !string.Equals(
                        NormalizeUrl(ReadString(existing, "url")),
                        requirement.Url,
                        StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var scopes = (JArray)existing["scopes"];
                for (int scopeIndex = 0; scopeIndex < status.MissingScopes.Length; scopeIndex++)
                {
                    scopes.Add(status.MissingScopes[scopeIndex]);
                }

                return;
            }

            throw new InvalidOperationException(
                $"Registry '{requirement.Name}' changed while Package Setup " +
                "was applying it. Refresh and try again.");
        }

        private static string GetManifestPath()
        {
            return Path.Combine(Path.GetFullPath(Path.Combine(Application.dataPath, "..")), ManifestRelativePath);
        }

        private static JObject ReadManifest(string path, out byte[] originalBytes)
        {
            if (!File.Exists(path))
            {
                throw new FileNotFoundException($"Could not find '{ManifestRelativePath}'.", path);
            }

            originalBytes = File.ReadAllBytes(path);
            using (var stream = new MemoryStream(originalBytes, false))
            using (var reader = new StreamReader(stream, Encoding.UTF8, true))
            {
                return JObject.Parse(reader.ReadToEnd());
            }
        }

        private static void WriteManifestAtomically(string manifestPath, JObject manifest, byte[] originalBytes)
        {
            string directory = Path.GetDirectoryName(manifestPath) ?? throw new InvalidOperationException(
                "Package manifest directory is missing.");
            string transactionName = "manifest.unityarchitect-" + Guid.NewGuid().ToString("N");
            string temporaryPath = Path.Combine(directory, transactionName + ".tmp");
            string backupPath = Path.Combine(directory, transactionName + ".bak");
            bool ownsTemporary = false;
            bool replacementAttempted = false;

            try
            {
                using (var stream = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    ownsTemporary = true;
                    using (var writer = new StreamWriter(stream, new UTF8Encoding(false)))
                    {
                        writer.Write(manifest.ToString(Formatting.Indented) + Environment.NewLine);
                    }
                }

                if (!originalBytes.SequenceEqual(File.ReadAllBytes(manifestPath)))
                {
                    throw new IOException("Package manifest changed during setup. Refresh and try again.");
                }

                // Replacement is atomic; the comparison is not a lock against other writers.
                replacementAttempted = true;
                File.Replace(temporaryPath, manifestPath, backupPath, true);
                ownsTemporary = false;
            }
            catch (Exception exception)
            {
                string cleanupError = ownsTemporary ? TryDeleteTransactionFile(temporaryPath) : string.Empty;
                string recovery = replacementAttempted
                    ? $" Manifest replacement outcome is unconfirmed. Inspect '{manifestPath}' and preserve any backup " +
                      $"at '{backupPath}' before retrying."
                    : string.Empty;
                throw new IOException(exception.Message + recovery + cleanupError, exception);
            }

            // A failed backup cleanup must not undo a committed manifest.
            string backupCleanupError = TryDeleteTransactionFile(backupPath);
            if (!string.IsNullOrEmpty(backupCleanupError))
            {
                Debug.LogWarning("Package manifest committed, but backup cleanup failed." + backupCleanupError);
            }
        }

        private static string TryDeleteTransactionFile(string path)
        {
            try
            {
                File.Delete(path);
                return string.Empty;
            }
            catch (Exception exception)
            {
                return $" Could not clean up '{path}': {exception.Message}";
            }
        }

        private static string ReadString(JObject source, string property)
        {
            JToken token = source[property];
            string value = token?.Type == JTokenType.String ? token.Value<string>()?.Trim() : null;
            if (string.IsNullOrEmpty(value))
            {
                throw new InvalidOperationException($"A scoped registry in '{ManifestRelativePath}' has an empty '{property}'.");
            }

            return value;
        }

        private static string NormalizeUrl(string value)
        {
            return value?.Trim().TrimEnd('/') ?? string.Empty;
        }
    }
}
