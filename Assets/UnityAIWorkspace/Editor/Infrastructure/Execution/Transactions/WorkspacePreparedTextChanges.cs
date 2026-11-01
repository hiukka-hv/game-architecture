using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace UnityAIWorkspace.Editor
{
    // Prepared payload storage is outside Assets and grants no ability to commit.
    // A future reviewed plan binds exact action IDs, adapter and payload digests.
    internal static class WorkspacePreparedTextChanges
    {
        internal const int MaxBytes = 128 * 1024;
        private static readonly Encoding Utf8 = new UTF8Encoding(false, true);

        internal static string Prepare(string projectId, string taskId, string turnId,
            string actionId, string proposedText)
        {
            CheckId(projectId);
            CheckId(taskId);
            CheckId(turnId);
            CheckId(actionId);
            if (proposedText == null)
                throw new ArgumentNullException(nameof(proposedText));
            var bytes = Utf8.GetBytes(proposedText);
            if (bytes.Length == 0 || bytes.Length > MaxBytes)
                throw new ArgumentException("Prepared text exceeds the 128 KiB budget.");
            var digest = Hash(bytes);
            var path = PayloadPath(projectId, taskId, turnId, actionId, digest);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            // Content-addressed write. Do not silently overwrite an existing payload.
            if (File.Exists(path))
            {
                if (Hash(File.ReadAllBytes(path)) != digest)
                    throw new InvalidDataException("Prepared text payload was modified.");
                return digest;
            }
            WorkspaceStoragePaths.WriteAtomic(path, proposedText);
            if (Hash(File.ReadAllBytes(path)) != digest)
                throw new IOException("Prepared payload verification failed.");
            return digest;
        }

        internal static byte[] ReadVerified(string projectId, string taskId, string turnId,
            string actionId, string expectedHash)
        {
            CheckId(projectId);
            CheckId(taskId);
            CheckId(turnId);
            CheckId(actionId);
            if (string.IsNullOrEmpty(expectedHash) || expectedHash.Length != 64 ||
                expectedHash.Any(c => !IsLowerHex(c)))
                throw new ArgumentException("Prepared payload needs an exact SHA-256 digest.");
            var path = PayloadPath(projectId, taskId, turnId, actionId, expectedHash);
            var file = new FileInfo(path);
            if (!file.Exists || file.Length < 1 || file.Length > MaxBytes ||
                (file.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new InvalidDataException("Prepared payload missing or unsafe.");
            var content = File.ReadAllBytes(path);
            if (Hash(content) != expectedHash)
                throw new InvalidDataException("Prepared payload hash no longer matches review.");
            // Ensure the declared text payload is decodable; never trust arbitrary bytes.
            Utf8.GetString(content);
            return content;
        }

        private static string PayloadPath(string projectId, string taskId, string turnId,
            string actionId, string digest) =>
            Path.Combine(WorkspaceStoragePaths.DataRoot, "Execution", "Prepared",
                projectId, taskId, turnId, actionId, digest + ".utf8");

        private static void CheckId(string value)
        {
            if (string.IsNullOrWhiteSpace(value) || value == "." || value == ".." ||
                value.Length > 128 ||
                value.Any(c => !(char.IsLetterOrDigit(c) || c == '_' || c == '-' || c == '.')))
                throw new ArgumentException("Invalid Task/payload identity.");
        }

        internal static string Hash(byte[] bytes)
        {
            using (var algorithm = SHA256.Create())
                return BitConverter.ToString(algorithm.ComputeHash(bytes))
                    .Replace("-", "").ToLowerInvariant();
        }

        private static bool IsLowerHex(char c) =>
            (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f');
    }
}
