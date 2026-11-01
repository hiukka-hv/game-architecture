using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace UnityAIWorkspace.Editor
{
    [Serializable]
    internal sealed class SourceEntry
    {
        public string path;
        public string sha256;
        public int lines;
        public string declarations;
        public string signatures;
    }

    [Serializable]
    internal sealed class SourceManifest
    {
        public string version = "1.0";
        public string root;
        public string generatedUtc;
        public int discovered;
        public int skipped;
        public bool truncated;
        public List<SourceEntry> entries = new List<SourceEntry>();
    }

    internal static class ProjectDiscovery
    {
        private static readonly Regex Declaration = new Regex(
            @"\b(class|interface|struct|enum)\s+([A-Za-z_][A-Za-z_0-9]*)",
            RegexOptions.Compiled);
        private static readonly Regex Signature = new Regex(
            @"\b(public|private|protected|internal)\s+(?:static\s+|virtual\s+|override\s+|async\s+|sealed\s+)*" +
            @"[A-Za-z_][A-Za-z_0-9<>,\[\]?\s]*\s+([A-Za-z_][A-Za-z_0-9]*)\s*\(",
            RegexOptions.Compiled);

        public static string SuggestedRoot
        {
            get
            {
                return "Assets";
            }
        }

        public static SourceManifest Scan(string root, int maxFiles, Action<float> progress)
        {
            root = (root ?? "").Replace('\\', '/').TrimEnd('/');
            if ((root != "Assets" && !root.StartsWith("Assets/", StringComparison.Ordinal)) ||
                !AssetDatabase.IsValidFolder(root))
                throw new InvalidOperationException("Scan root must be an existing folder inside Assets.");

            var manifest = new SourceManifest
            {
                root = root,
                generatedUtc = DateTime.UtcNow.ToString("O")
            };

            var paths = AssetDatabase.FindAssets("t:MonoScript", new[] {root})
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(path => path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) &&
                               !WorkspaceStoragePaths.IsWorkspaceAsset(path))
                .Distinct()
                .OrderBy(path => path, StringComparer.Ordinal)
                .ToArray();

            manifest.discovered = paths.Length;
            manifest.truncated = paths.Length > maxFiles;

            for (var i = 0; i < paths.Length && i < maxFiles; ++i)
            {
                progress?.Invoke((float)i / Math.Max(1, Math.Min(paths.Length, maxFiles)));
                var path = paths[(int)Math.Floor((double)i * paths.Length / Math.Min(paths.Length, maxFiles))];
                try
                {
                    var info = new FileInfo(path);
                    if (!info.Exists || info.Length > 262144)
                    {
                        manifest.skipped++;
                        continue;
                    }

                    var bytes = File.ReadAllBytes(path);
                    var contents = Encoding.UTF8.GetString(bytes);
                    var lines = contents.Split('\n');
                    var declarations = new HashSet<string>(StringComparer.Ordinal);
                    var signatures = new HashSet<string>(StringComparer.Ordinal);
                    for (var j = 0; j < lines.Length; ++j)
                    {
                        var line = lines[j].Trim();
                        if (line.StartsWith("//", StringComparison.Ordinal))
                            continue;
                        foreach (Match match in Declaration.Matches(line))
                            declarations.Add(match.Groups[2].Value);
                        foreach (Match match in Signature.Matches(line))
                        {
                            if (signatures.Count < 16)
                                signatures.Add(match.Groups[2].Value);
                        }
                    }

                    string sha;
                    using (var sha256 = SHA256.Create())
                        sha = BitConverter.ToString(sha256.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();

                    manifest.entries.Add(new SourceEntry
                    {
                        path = path,
                        sha256 = sha,
                        lines = lines.Length,
                        declarations = string.Join(", ", declarations.OrderBy(x => x)),
                        signatures = string.Join(", ", signatures.OrderBy(x => x))
                    });
                }
                catch (Exception exception)
                {
                    Debug.LogWarning("Unity AI Workspace: skipped " + path + ": " + exception.Message);
                    manifest.skipped++;
                }
            }
            progress?.Invoke(1);
            return manifest;
        }

        public static string ReadWithLineNumbers(string path, int maxChars)
        {
            if (string.IsNullOrEmpty(path) ||
                !path.StartsWith("Assets/", StringComparison.Ordinal) ||
                WorkspaceStoragePaths.IsWorkspaceAsset(path) ||
                !path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Invalid source path.");

            var lines = File.ReadAllLines(path);
            var result = new StringBuilder(maxChars + 300);
            result.AppendLine("FILE: " + path);
            for (var i = 0; i < lines.Length; ++i)
            {
                var line = (i + 1) + ": " + lines[i];
                if (result.Length + line.Length > maxChars)
                {
                    result.AppendLine("TRUNCATED: remaining code was not supplied.");
                    break;
                }
                result.AppendLine(line);
            }
            return result.ToString();
        }

        public static string ExportDirectory
        {
            get
            {
                return WorkspaceStoragePaths.GeneratedRoot;
            }
        }

        public static string Save(string fileName, string content)
        {
            if (string.IsNullOrWhiteSpace(fileName) ||
                Path.IsPathRooted(fileName) ||
                fileName != Path.GetFileName(fileName) ||
                fileName == "." || fileName == "..")
                throw new ArgumentException("Export filename must be a single file name.", nameof(fileName));
            Directory.CreateDirectory(ExportDirectory);
            var destination = Path.Combine(ExportDirectory, fileName);
            File.WriteAllText(destination, content, new UTF8Encoding(false));
            return destination;
        }
    }
}
