using System;
using System.Collections.Generic;

namespace UnityArchitect.Editor.PackageManagement
{
    internal sealed class UnityArchitectScopedRegistryRequirement
    {
        public string Name { get; }
        public string Url { get; }
        public string[] Scopes { get; }

        public UnityArchitectScopedRegistryRequirement(ScopedRegistryRequirementDto source, string manifestPath)
        {
            if (source == null)
            {
                throw new ArgumentNullException(nameof(source));
            }

            Name = RequireText(source.name, "name", manifestPath);
            Url = NormalizeUrl(RequireText(source.url, "url", manifestPath), manifestPath);

            string[] sourceScopes = source.scopes ?? Array.Empty<string>();
            if (sourceScopes.Length == 0)
            {
                throw new InvalidOperationException($"Scoped registry '{Name}' in '{manifestPath}' must " + "declare at least one scope.");
            }

            var scopes = new SortedSet<string>(StringComparer.Ordinal);
            for (int index = 0; index < sourceScopes.Length; index++)
            {
                string scope = RequireText(sourceScopes[index], $"scopes[{index}]", manifestPath);
                if (!scope.Contains("."))
                {
                    throw new InvalidOperationException(
                        $"Scoped registry '{Name}' in '{manifestPath}' has " +
                        $"invalid scope '{scope}'. Use a reverse-domain " +
                        "package scope such as 'com.vendor'.");
                }

                scopes.Add(scope);
            }

            Scopes = new string[scopes.Count];
            scopes.CopyTo(Scopes);
        }

        private static string NormalizeUrl(string value, string manifestPath)
        {
            if (!Uri.TryCreate(value, UriKind.Absolute, out Uri uri) ||
                !string.Equals(
                    uri.Scheme,
                    Uri.UriSchemeHttps,
                    StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    $"Scoped registry URL '{value}' in '{manifestPath}' " +
                    "must be an absolute HTTPS URL.");
            }

            return value.TrimEnd('/');
        }

        private static string RequireText(string value, string field, string manifestPath)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                throw new InvalidOperationException(
                    $"Package requirements manifest '{manifestPath}' has " +
                    $"an empty scoped registry '{field}'.");
            }

            return value.Trim();
        }
    }
}
