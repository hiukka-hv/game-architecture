using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace UnityLiveBridge.Editor
{
    /// <summary>Project-relative allowlists; link traversal and bridge self-edits are excluded.</summary>
    internal static class BridgePaths
    {
        public const string ToolRoot = "Assets/UnityLiveBridge";
        public const int MaxTextBytes = 262144;
        public static string ProjectRoot { get { return Directory.GetParent(Application.dataPath).FullName; } }
        public static string StateRoot { get { return Path.Combine(ProjectRoot, "Library", "UnityLiveBridge"); } }
        public static string Normalize(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) throw new BridgeFault("invalid_path", "Use a project-relative Assets path.");
            string normalized = path.Replace('\\', '/').TrimEnd('/');
            if (Path.IsPathRooted(normalized) || normalized.IndexOf(':') >= 0 || normalized.IndexOf('\0') >= 0)
                throw new BridgeFault("invalid_path", "Absolute paths are not allowed.");
            foreach (string part in normalized.Split('/'))
                if (part == ".." || part == "." || part.Length == 0) throw new BridgeFault("invalid_path", "Path traversal is not allowed.");
            if (normalized != "Assets" && !normalized.StartsWith("Assets/", StringComparison.Ordinal))
                throw new BridgeFault("invalid_path", "Only Assets paths are supported.");
            return normalized;
        }
        public static bool Within(string path, string root) { return path == root || path.StartsWith(root + "/", StringComparison.Ordinal); }
        public static string Check(string path, bool write)
        {
            string normalized = Normalize(path);
            if (write && (string.Equals(normalized, ToolRoot, StringComparison.OrdinalIgnoreCase) || normalized.StartsWith(ToolRoot + "/", StringComparison.OrdinalIgnoreCase)))
                throw new BridgeFault("protected_path", "The bridge cannot edit itself remotely.");
            List<string> roots = write ? BridgeSettings.instance.writeRoots : BridgeSettings.instance.readRoots;
            bool allowed = false;
            foreach (string root in roots) if (Within(normalized, Normalize(root))) { allowed = true; break; }
            if (!allowed) throw new BridgeFault("outside_scope", "This path is outside the Editor window's allowed folders.");
            string full = Path.GetFullPath(Path.Combine(ProjectRoot, normalized));
            string current = full;
            while (!string.IsNullOrEmpty(current) && current != ProjectRoot)
            {
                if ((File.Exists(current) || Directory.Exists(current)) && (File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                    throw new BridgeFault("linked_path", "Symbolic links/junctions are not supported.");
                current = Path.GetDirectoryName(current);
            }
            return full;
        }
        public static bool TextExtension(string path, bool write)
        {
            string extension = Path.GetExtension(path).ToLowerInvariant();
            switch (extension)
            {
                case ".cs": case ".json": case ".asmdef": case ".asmref": case ".md": case ".txt":
                case ".uss": case ".uxml": case ".shader": case ".cginc": return true;
                case ".asset": case ".unity": case ".prefab": case ".meta": return !write;
                default: return false;
            }
        }
        public static string Hash(byte[] bytes)
        {
            using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
        }
        public static string HashFile(string path)
        {
            if (!File.Exists(path)) return "MISSING";
            using (var sha = SHA256.Create())
            using (var stream = File.OpenRead(path)) return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }
        public static void WriteState(string path, string text)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temporary = path + ".tmp";
            File.WriteAllText(temporary, text, new UTF8Encoding(false));
            if (File.Exists(path)) File.Delete(path);
            File.Move(temporary, path);
        }
        public static string ProposalPath(string id)
        {
            Guid parsed;
            if (!Guid.TryParseExact(id, "N", out parsed)) throw new BridgeFault("invalid_id", "Invalid proposal ID.");
            return Path.Combine(StateRoot, "Proposals", id + ".json");
        }
    }
}
