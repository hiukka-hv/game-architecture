using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>
    /// Writes Game Setup copies: each with a new GUID (or its recorded one), its references moved to the game's
    /// copies, its main object renamed, and an entry in the game's record. Writes all or nothing: a failure deletes
    /// every file the run wrote. Never writes over a file the record does not list.
    /// </summary>
    internal static class GameSetupCopier
    {
        /// <summary>Creates the rows Create picks (see <see cref="GameSetupPlanner.ToCreate"/>) and returns their paths.</summary>
        internal static List<string> Create(IReadOnlyList<GameSetupRow> rows, string game, GameSetupRecord record)
        {
            List<GameSetupRow> chosen = GameSetupPlanner.ToCreate(rows);
            Dictionary<string, string> map = GameSetupPlanner.ExistingCopies(rows);
            foreach (GameSetupRow row in chosen)
            {
                map[row.Source.Guid] = GUID.Generate().ToString();
            }

            Write(chosen.Select(row => (row, map[row.Source.Guid])).ToList(), map, game, record, null);
            return chosen.Select(row => row.CopyPath).ToList();
        }

        /// <summary>
        /// Writes the source again over a recorded copy, keeping the copy's GUID and its import settings, so every
        /// reference the game made to it still holds. The caller checks the copy is committed and asks first.
        /// </summary>
        internal static void Replace(GameSetupRow row, IReadOnlyList<GameSetupRow> rows, string game,
            GameSetupRecord record)
        {
            if (row.Entry == null || row.State == GameSetupState.CopyDeleted)
            {
                throw new InvalidOperationException($"{row.Source.Path} has no copy to replace.");
            }

            string meta = File.ReadAllText(row.CopyPath + ".meta");
            Write(new List<(GameSetupRow, string)> { (row, row.Entry.CopyGuid) }, GameSetupPlanner.ExistingCopies(rows),
                game, record, meta);
        }

        /// <summary>Copies a source whose copy the game deleted, under the copy's old GUID so old references come back.</summary>
        internal static void CopyAgain(GameSetupRow row, IReadOnlyList<GameSetupRow> rows, string game,
            GameSetupRecord record)
        {
            if (row.State != GameSetupState.CopyDeleted)
            {
                throw new InvalidOperationException($"{row.Source.Path} still has its copy.");
            }

            if (File.Exists(row.CopyPath))
            {
                throw new InvalidOperationException($"{row.CopyPath} already exists and is not the recorded copy.");
            }

            Dictionary<string, string> map = GameSetupPlanner.ExistingCopies(rows);
            map[row.Source.Guid] = row.Entry.CopyGuid;
            Write(new List<(GameSetupRow, string)> { (row, row.Entry.CopyGuid) }, map, game, record, null);
        }

        /// <summary>Records an asset the game already has as the copy of a source, as it is now.</summary>
        internal static void Link(GameSetupRow row, string copyPath, GameSetupRecord record, string game)
        {
            string copyGuid = AssetDatabase.AssetPathToGUID(copyPath);
            if (string.IsNullOrEmpty(copyGuid))
            {
                throw new ArgumentException($"{copyPath} is not an asset.", nameof(copyPath));
            }

            record = EnsureRecord(record, game);
            record.Set(new GameSetupRecord.Entry(row.Source.Guid, copyGuid, GameSetupFiles.HashOfAsset(row.Source.Path),
                GameSetupFiles.HashOfAsset(copyPath)));
            SaveRecord(record);
        }

        private static void Write(IReadOnlyList<(GameSetupRow Row, string CopyGuid)> copies,
            IReadOnlyDictionary<string, string> map, string game, GameSetupRecord record, string keptMeta)
        {
            if (copies.Count == 0)
            {
                return;
            }

            var written = new List<string>();
            var folders = new List<string>();
            var backups = new Dictionary<string, byte[]>(StringComparer.Ordinal);
            try
            {
                foreach ((GameSetupRow row, string copyGuid) in copies)
                {
                    WriteOne(row, game, copyGuid, map, keptMeta, written, folders, backups);
                }

                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                record = EnsureRecord(record, game);
                foreach ((GameSetupRow row, string copyGuid) in copies)
                {
                    record.Set(new GameSetupRecord.Entry(row.Source.Guid, copyGuid,
                        GameSetupFiles.HashOfAsset(row.Source.Path), GameSetupFiles.HashOfAsset(row.CopyPath)));
                }

                SaveRecord(record);
            }
            catch
            {
                Undo(written, folders, backups);
                throw;
            }
        }

        private static void WriteOne(GameSetupRow row, string game, string copyGuid,
            IReadOnlyDictionary<string, string> map, string keptMeta, List<string> written, List<string> folders,
            Dictionary<string, byte[]> backups)
        {
            string target = row.CopyPath;
            bool replacing = keptMeta != null;
            if (!replacing && (File.Exists(target) || File.Exists(target + ".meta")))
            {
                throw new IOException($"{target} already exists; Game Setup never writes over a file it did not make.");
            }

            CreateFolders(Path.GetDirectoryName(target)?.Replace('\\', '/'), folders);
            string full = GameSetupFiles.FullPath(row.Source.Path);
            byte[] content = File.ReadAllBytes(full);
            if (GameSetupFiles.IsText(content))
            {
                string text = GameSetupFiles.Remap(Encoding.UTF8.GetString(content), map);
                if (target.EndsWith(".asset", StringComparison.Ordinal))
                {
                    text = GameSetupFiles.RenameMainObject(text, row.Source.Name,
                        Path.GetFileNameWithoutExtension(target));
                }

                content = Encoding.UTF8.GetBytes(text);
            }

            if (replacing)
            {
                backups[target] = File.ReadAllBytes(target);
            }
            else
            {
                written.Add(target + ".meta");
                File.WriteAllText(target + ".meta", GameSetupFiles.MetaFor(File.ReadAllText(full + ".meta"), copyGuid));
            }

            written.Add(target);
            File.WriteAllBytes(target, content);
        }

        private static void CreateFolders(string folder, List<string> created)
        {
            if (string.IsNullOrEmpty(folder) || Directory.Exists(folder))
            {
                return;
            }

            CreateFolders(Path.GetDirectoryName(folder)?.Replace('\\', '/'), created);
            Directory.CreateDirectory(folder);
            created.Add(folder);
        }

        private static void Undo(List<string> written, List<string> folders, Dictionary<string, byte[]> backups)
        {
            foreach (string path in written)
            {
                if (backups.TryGetValue(path, out byte[] original))
                {
                    Retry(path, () => File.WriteAllBytes(path, original));
                }
                else if (File.Exists(path))
                {
                    Retry(path, () => File.Delete(path));
                }
            }

            for (int index = folders.Count - 1; index >= 0; index--)
            {
                string folder = folders[index];
                if (Directory.Exists(folder) && !Directory.EnumerateFileSystemEntries(folder).Any())
                {
                    Retry(folder, () => Directory.Delete(folder));
                    Retry(folder, () => File.Delete(folder + ".meta"));
                }
            }

            AssetDatabase.Refresh();
        }

        /// <summary>
        /// Undoes one file, trying again while the Editor's file watcher or a scanner still holds a file just written.
        /// A file that stays held is logged, so the rest of the run is still undone.
        /// </summary>
        private static void Retry(string path, Action action)
        {
            for (int attempt = 1; ; attempt++)
            {
                try
                {
                    action();
                    return;
                }
                catch (IOException) when (attempt < 20)
                {
                    System.Threading.Thread.Sleep(50);
                }
                catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
                {
                    Debug.LogError($"Game Setup could not undo {path}: {exception.Message}. Delete it by hand.");
                    return;
                }
            }
        }

        private static GameSetupRecord EnsureRecord(GameSetupRecord record, string game)
        {
            if (record != null)
            {
                return record;
            }

            string path = GameSetupPlanner.RecordPath(game);
            record = AssetDatabase.LoadAssetAtPath<GameSetupRecord>(path);
            if (record != null)
            {
                return record;
            }

            var folders = new List<string>();
            CreateFolders(Path.GetDirectoryName(path)?.Replace('\\', '/'), folders);
            if (folders.Count > 0)
            {
                AssetDatabase.Refresh();
            }

            record = ScriptableObject.CreateInstance<GameSetupRecord>();
            AssetDatabase.CreateAsset(record, path);
            return record;
        }

        private static void SaveRecord(GameSetupRecord record)
        {
            EditorUtility.SetDirty(record);
            AssetDatabase.SaveAssetIfDirty(record);
        }
    }
}
