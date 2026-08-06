using System;
using System.IO;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEngine;

namespace Game.Editor
{
    [InitializeOnLoad]
    internal static class PackageManifestResolver
    {
        private const string ManifestPath = "Packages/manifest.json";
        private const string SessionHashKey =
            "UnityArchitect.PackageManifestResolver.Hash";
        private const double PollIntervalSeconds = 0.5d;

        private static double _nextPollTime;

        static PackageManifestResolver()
        {
            EditorApplication.update -= Poll;
            EditorApplication.update += Poll;
        }

        private static void Poll()
        {
            double now = EditorApplication.timeSinceStartup;

            if (now < _nextPollTime)
            {
                return;
            }

            _nextPollTime = now + PollIntervalSeconds;

            if (EditorApplication.isCompiling ||
                EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode ||
                !File.Exists(ManifestPath))
            {
                return;
            }

            string hash;

            try
            {
                hash = ComputeHash(ManifestPath);
            }
            catch (Exception exception)
            {
                Debug.LogWarning(
                    $"Could not inspect package manifest: {exception.Message}");
                return;
            }

            if (string.Equals(
                    SessionState.GetString(SessionHashKey, string.Empty),
                    hash,
                    StringComparison.Ordinal))
            {
                return;
            }

            // Record before resolving so a domain reload cannot start a loop.
            SessionState.SetString(SessionHashKey, hash);
            Client.Resolve();
        }

        private static string ComputeHash(string path)
        {
            using (SHA256 algorithm = SHA256.Create())
            using (FileStream stream = File.OpenRead(path))
            {
                return Convert.ToBase64String(
                    algorithm.ComputeHash(stream));
            }
        }
    }
}
