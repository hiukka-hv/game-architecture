using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace UnityArchitect.Editor.PackageManagement
{
    internal enum UnityArchitectScopedRegistryState
    {
        Ready = 0,
        Missing = 1,
        MissingScopes = 2,
        Conflict = 3,
        InvalidManifest = 4
    }

    internal readonly struct UnityArchitectScopedRegistryStatus
    {
        public UnityArchitectScopedRegistryState State { get; }
        public string Message { get; }
        public string[] MissingScopes { get; }

        public bool IsReady =>
            State == UnityArchitectScopedRegistryState.Ready;

        public bool CanRepair =>
            State == UnityArchitectScopedRegistryState.Missing ||
            State == UnityArchitectScopedRegistryState.MissingScopes;

        public UnityArchitectScopedRegistryStatus(
            UnityArchitectScopedRegistryState state,
            string message,
            string[] missingScopes = null)
        {
            State = state;
            Message = message ?? string.Empty;
            MissingScopes = missingScopes ?? Array.Empty<string>();
        }
    }

    internal static class UnityArchitectScopedRegistryManifest
    {
        private const string ManifestRelativePath = "Packages/manifest.json";

        public static UnityArchitectScopedRegistryStatus Inspect(
            UnityArchitectScopedRegistryRequirement requirement)
        {
            if (requirement == null)
            {
                throw new ArgumentNullException(nameof(requirement));
            }

            try
            {
                JObject manifest = ReadManifest(out _);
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

        public static string BuildConfirmation(
            IReadOnlyList<UnityArchitectScopedRegistryRequirement> registries)
        {
            if (registries == null)
            {
                throw new ArgumentNullException(nameof(registries));
            }

            var builder = new StringBuilder();
            builder.AppendLine(
                "Package Setup will update Packages/manifest.json with:");

            for (int index = 0; index < registries.Count; index++)
            {
                UnityArchitectScopedRegistryRequirement registry =
                    registries[index];
                UnityArchitectScopedRegistryStatus status = Inspect(registry);
                if (!status.CanRepair)
                {
                    continue;
                }

                builder.AppendLine();
                builder.AppendLine(registry.Name);
                builder.AppendLine(registry.Url);
                string[] scopes = status.State ==
                                  UnityArchitectScopedRegistryState.Missing
                    ? registry.Scopes
                    : status.MissingScopes;
                builder.Append("Scopes: ");
                builder.AppendLine(string.Join(", ", scopes));
            }

            builder.AppendLine();
            builder.Append(
                "Existing dependencies and unrelated registry scopes are " +
                "preserved.");
            return builder.ToString();
        }

        public static bool TryEnsure(
            IReadOnlyList<UnityArchitectScopedRegistryRequirement> registries,
            out bool changed,
            out string error)
        {
            if (registries == null)
            {
                throw new ArgumentNullException(nameof(registries));
            }

            changed = false;
            error = string.Empty;

            try
            {
                JObject manifest = ReadManifest(out string manifestPath);
                for (int index = 0; index < registries.Count; index++)
                {
                    UnityArchitectScopedRegistryRequirement registry =
                        registries[index];
                    UnityArchitectScopedRegistryStatus status =
                        Inspect(manifest, registry);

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

                if (changed)
                {
                    WriteManifestAtomically(manifestPath, manifest);
                }

                return true;
            }
            catch (Exception exception)
            {
                error = exception.Message;
                return false;
            }
        }

        private static UnityArchitectScopedRegistryStatus Inspect(
            JObject manifest,
            UnityArchitectScopedRegistryRequirement requirement)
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

            JObject matchingUrl = null;
            for (int index = 0; index < registries.Count; index++)
            {
                if (!(registries[index] is JObject existing))
                {
                    return new UnityArchitectScopedRegistryStatus(
                        UnityArchitectScopedRegistryState.InvalidManifest,
                        $"'{ManifestRelativePath}' scoped registry at index " +
                        $"{index} must be an object.");
                }

                string name = ReadString(existing, "name");
                string url = NormalizeUrl(ReadString(existing, "url"));
                if (string.Equals(
                        url,
                        requirement.Url,
                        StringComparison.OrdinalIgnoreCase))
                {
                    matchingUrl = existing;
                    break;
                }

                if (string.Equals(
                        name,
                        requirement.Name,
                        StringComparison.OrdinalIgnoreCase))
                {
                    return new UnityArchitectScopedRegistryStatus(
                        UnityArchitectScopedRegistryState.Conflict,
                        $"Registry name '{requirement.Name}' already points " +
                        $"to '{url}', not '{requirement.Url}'.");
                }
            }

            if (matchingUrl == null)
            {
                return new UnityArchitectScopedRegistryStatus(
                    UnityArchitectScopedRegistryState.Missing,
                    $"Registry '{requirement.Name}' is not configured.",
                    requirement.Scopes);
            }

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
                    manifest.AddFirst(
                        new JProperty("scopedRegistries", registries));
                }
                else
                {
                    dependencies.AddBeforeSelf(
                        new JProperty("scopedRegistries", registries));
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
                for (int scopeIndex = 0;
                     scopeIndex < status.MissingScopes.Length;
                     scopeIndex++)
                {
                    scopes.Add(status.MissingScopes[scopeIndex]);
                }

                return;
            }

            throw new InvalidOperationException(
                $"Registry '{requirement.Name}' changed while Package Setup " +
                "was applying it. Refresh and try again.");
        }

        private static JObject ReadManifest(out string path)
        {
            string projectRoot = Path.GetFullPath(
                Path.Combine(Application.dataPath, ".."));
            path = Path.Combine(projectRoot, "Packages", "manifest.json");
            if (!File.Exists(path))
            {
                throw new FileNotFoundException(
                    $"Could not find '{ManifestRelativePath}'.",
                    path);
            }

            return JObject.Parse(File.ReadAllText(path));
        }

        private static void WriteManifestAtomically(
            string manifestPath,
            JObject manifest)
        {
            string directory = Path.GetDirectoryName(manifestPath) ??
                               throw new InvalidOperationException(
                                   "Package manifest directory is missing.");
            string temporaryPath = Path.Combine(
                directory,
                "manifest.unityarchitect.tmp");
            string backupPath = Path.Combine(
                directory,
                "manifest.unityarchitect.bak");

            try
            {
                File.WriteAllText(
                    temporaryPath,
                    manifest.ToString(Formatting.Indented) +
                    Environment.NewLine,
                    new UTF8Encoding(false));
                File.Replace(
                    temporaryPath,
                    manifestPath,
                    backupPath,
                    true);
                File.Delete(backupPath);
            }
            catch
            {
                if (File.Exists(backupPath))
                {
                    File.Copy(backupPath, manifestPath, true);
                    File.Delete(backupPath);
                }

                throw;
            }
            finally
            {
                if (File.Exists(temporaryPath))
                {
                    File.Delete(temporaryPath);
                }
            }
        }

        private static string ReadString(JObject source, string property)
        {
            string value = source[property]?.Value<string>()?.Trim();
            if (string.IsNullOrEmpty(value))
            {
                throw new InvalidOperationException(
                    $"A scoped registry in '{ManifestRelativePath}' has an " +
                    $"empty '{property}'.");
            }

            return value;
        }

        private static string NormalizeUrl(string value)
        {
            return value?.Trim().TrimEnd('/') ?? string.Empty;
        }
    }
}
