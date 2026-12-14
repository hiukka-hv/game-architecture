using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Localization.Editor
{
    /// <summary>
    /// Copies the files a migration is about to write so a failed migration can put them back.
    /// </summary>
    internal sealed class LocalizationMigrationBackup
    {
        private readonly string _directory = Path.Combine(
            Path.GetTempPath(),
            "UnityArchitectLocalization",
            Guid.NewGuid().ToString("N"));

        private readonly Dictionary<string, string> _backups = new Dictionary<string, string>();
        private readonly List<string> _attempted = new List<string>();

        public void Capture(IEnumerable<string> paths)
        {
            Directory.CreateDirectory(_directory);

            foreach (string path in paths)
            {
                string backup = Path.Combine(_directory, path);
                Directory.CreateDirectory(Path.GetDirectoryName(backup));
                File.Copy(path, backup);
                _backups.Add(path, backup);
            }
        }

        /// <summary>Records that the path is about to be written, so a restore must cover it.</summary>
        public void MarkAttempted(string path)
        {
            _attempted.Add(path);
        }

        /// <summary>Restores every attempted path, newest first, and returns the exception to throw.</summary>
        public AggregateException RestoreAfterFailure(Exception failure)
        {
            var errors = new List<Exception> { failure };

            foreach (string path in _attempted.AsEnumerable().Reverse())
            {
                try
                {
                    File.Copy(_backups[path], path, true);
                    AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                }
                catch (Exception recoveryFailure)
                {
                    errors.Add(new IOException($"Could not restore '{path}'.", recoveryFailure));
                }
            }

            string outcome = errors.Count == 1
                ? "Attempted writes were restored. "
                : "Recovery is incomplete; inspect the inner errors. ";
            return new AggregateException(
                "Localization migration failed. " + outcome +
                $"Backups are retained at '{_directory}'. Scan again before retrying.",
                errors);
        }

        /// <summary>Deletes the backup. A leftover directory must not turn a committed migration into a rollback.</summary>
        public void DeleteQuietly()
        {
            try
            {
                Directory.Delete(_directory, true);
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                Debug.LogWarning($"Migration succeeded; backup remains at '{_directory}'.");
            }
        }
    }
}
