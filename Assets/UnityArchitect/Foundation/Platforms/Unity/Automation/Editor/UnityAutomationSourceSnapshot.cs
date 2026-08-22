using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Automation.Editor
{
    internal static class UnityAutomationSourceSnapshot
    {
        private static readonly HashSet<string> ExcludedRootDirectories =
            new HashSet<string>(
                new[]
                {
                    ".git",
                    "Library",
                    "Logs",
                    "obj",
                    "Temp",
                    "UserSettings"
                },
                StringComparer.OrdinalIgnoreCase);

        public static bool TryValidateDeclared(
            IReadOnlyCollection<UnityAutomationProtocol.SourceEntry> entries,
            string declaredHash,
            out string reason)
        {
            if (entries == null || entries.Count == 0)
            {
                reason = "At least one source entry is required.";
                return false;
            }

            HashSet<string> paths = new HashSet<string>(
                StringComparer.Ordinal);
            foreach (UnityAutomationProtocol.SourceEntry entry in entries)
            {
                if (entry == null)
                {
                    reason = "Source entries must not be null.";
                    return false;
                }

                if (!TryResolvePath(entry.Path, out _, out reason))
                {
                    return false;
                }

                if (!paths.Add(entry.Path))
                {
                    reason =
                        $"Duplicate source path '{entry.Path}' is not allowed.";
                    return false;
                }

                if (entry.Exists &&
                    !IsLowerSha256(entry.Sha256))
                {
                    reason =
                        $"Source entry '{entry.Path}' has an invalid SHA-256.";
                    return false;
                }

                if (!entry.Exists &&
                    !string.IsNullOrEmpty(entry.Sha256))
                {
                    reason =
                        $"Missing source entry '{entry.Path}' must have an " +
                        "empty SHA-256.";
                    return false;
                }
            }

            string computedHash = ComputeAggregateHash(entries);
            if (!string.Equals(
                    computedHash,
                    declaredHash,
                    StringComparison.Ordinal))
            {
                reason =
                    "The declared source hash does not match its source entries.";
                return false;
            }

            reason = null;
            return true;
        }

        public static bool TryVerifyCurrent(
            UnityAutomationProtocol.Request request,
            out string reason)
        {
            if (!TryValidateDeclared(
                    request.SourceEntries,
                    request.SourceHash,
                    out reason))
            {
                return false;
            }

            foreach (UnityAutomationProtocol.SourceEntry entry in
                     request.SourceEntries)
            {
                TryResolvePath(entry.Path, out string fullPath, out _);
                bool exists = File.Exists(fullPath);
                if (exists != entry.Exists)
                {
                    reason =
                        $"Source state changed for '{entry.Path}' after the " +
                        "request was created.";
                    return false;
                }

                if (!exists)
                {
                    continue;
                }

                string currentHash = FileSha256(fullPath);
                if (!string.Equals(
                        currentHash,
                        entry.Sha256,
                        StringComparison.Ordinal))
                {
                    reason =
                        $"Source content changed for '{entry.Path}' after the " +
                        "request was created.";
                    return false;
                }
            }

            reason = null;
            return true;
        }

        public static string ComputeAggregateHash(
            IEnumerable<UnityAutomationProtocol.SourceEntry> entries)
        {
            StringBuilder canonical = new StringBuilder();
            foreach (UnityAutomationProtocol.SourceEntry entry in entries
                         .OrderBy(value => value.Path, StringComparer.Ordinal))
            {
                canonical.Append(entry.Path);
                canonical.Append('\0');
                canonical.Append(entry.Exists ? '1' : '0');
                canonical.Append('\0');
                canonical.Append(entry.Sha256 ?? string.Empty);
                canonical.Append('\n');
            }

            return BytesSha256(
                Encoding.UTF8.GetBytes(canonical.ToString()));
        }

        public static string FileSha256(string path)
        {
            using (FileStream stream = File.OpenRead(path))
            using (SHA256 algorithm = SHA256.Create())
            {
                return ToLowerHex(algorithm.ComputeHash(stream));
            }
        }

        internal static bool TryResolvePath(
            string relativePath,
            out string fullPath,
            out string reason)
        {
            fullPath = null;
            if (string.IsNullOrWhiteSpace(relativePath) ||
                relativePath.Contains("\\") ||
                relativePath.StartsWith("/", StringComparison.Ordinal) ||
                Path.IsPathRooted(relativePath))
            {
                reason =
                    "Source paths must be non-empty project-relative paths " +
                    "using forward slashes.";
                return false;
            }

            string[] segments = relativePath.Split('/');
            if (segments.Any(
                    segment =>
                        string.IsNullOrEmpty(segment) ||
                        segment == "." ||
                        segment == ".."))
            {
                reason =
                    $"Source path '{relativePath}' contains an invalid segment.";
                return false;
            }

            if (ExcludedRootDirectories.Contains(segments[0]))
            {
                reason =
                    $"Generated root '{segments[0]}' cannot be a source entry.";
                return false;
            }

            string projectRoot = Path.GetFullPath(
                Path.Combine(Application.dataPath, ".."));
            string candidate = Path.GetFullPath(
                Path.Combine(
                    projectRoot,
                    relativePath.Replace(
                        '/',
                        Path.DirectorySeparatorChar)));
            string rootPrefix =
                projectRoot.TrimEnd(
                    Path.DirectorySeparatorChar,
                    Path.AltDirectorySeparatorChar) +
                Path.DirectorySeparatorChar;
            StringComparison comparison =
                Path.DirectorySeparatorChar == '\\'
                    ? StringComparison.OrdinalIgnoreCase
                    : StringComparison.Ordinal;

            if (!candidate.StartsWith(rootPrefix, comparison))
            {
                reason =
                    $"Source path '{relativePath}' escapes the project root.";
                return false;
            }

            if (Directory.Exists(candidate))
            {
                reason =
                    $"Source path '{relativePath}' identifies a directory.";
                return false;
            }

            fullPath = candidate;
            reason = null;
            return true;
        }

        private static string BytesSha256(byte[] bytes)
        {
            using (SHA256 algorithm = SHA256.Create())
            {
                return ToLowerHex(algorithm.ComputeHash(bytes));
            }
        }

        private static string ToLowerHex(byte[] bytes)
        {
            StringBuilder builder = new StringBuilder(bytes.Length * 2);
            for (int index = 0; index < bytes.Length; index++)
            {
                builder.Append(bytes[index].ToString("x2"));
            }

            return builder.ToString();
        }

        private static bool IsLowerSha256(string value)
        {
            if (string.IsNullOrEmpty(value) || value.Length != 64)
            {
                return false;
            }

            for (int index = 0; index < value.Length; index++)
            {
                char character = value[index];
                bool isDigit = character >= '0' && character <= '9';
                bool isLowerHex = character >= 'a' && character <= 'f';
                if (!isDigit && !isLowerHex)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
