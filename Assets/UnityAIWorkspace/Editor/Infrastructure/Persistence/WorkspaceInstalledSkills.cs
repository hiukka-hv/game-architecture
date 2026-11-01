using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEngine;

namespace UnityAIWorkspace.Editor
{
    internal static class WorkspaceInstalledSkills
    {
        [Serializable]
        internal sealed class Skill
        {
            public string id, name, description, source, version, installedUtc, lastAttachedUtc;
            public bool enabled = true;
        }
        [Serializable]
        private sealed class Registry { public List<Skill> skills = new List<Skill>(); }
        private static Registry registry;
        private static string Root => Path.Combine(WorkspaceStoragePaths.DataRoot, "Skills", "Installed");
        public static List<Skill> Installed
        {
            get
            {
                if (registry == null)
                    registry = File.Exists(Path.Combine(Root, "registry.json"))
                        ? JsonUtility.FromJson<Registry>(File.ReadAllText(Path.Combine(Root, "registry.json"))) : new Registry();
                if (registry == null || registry.skills == null) throw new InvalidDataException("Skill registry is invalid; original file preserved.");
                return registry.skills;
            }
        }
        public static string FilePath(Skill skill) => Path.Combine(Root, skill.id, "SKILL.md");
        public static void Save()
        {
            Directory.CreateDirectory(Root);
            var path = Path.Combine(Root, "registry.json");
            File.WriteAllText(path + ".tmp", JsonUtility.ToJson(registry, true));
            if (File.Exists(path)) File.Replace(path + ".tmp", path, path + ".bak");
            else File.Move(path + ".tmp", path);
        }
        // Import either one SKILL.md file or a complete Skill folder.
        // A file import copies only SKILL.md, never unrelated sibling assets.
        public static void Install(string source, bool replace = false,
            string version = "local import", bool enable = true)
        {
            var fileImport = File.Exists(source);
            if (fileImport && Path.GetFileName(source) != "SKILL.md")
                throw new InvalidDataException("Select a file named SKILL.md.");
            var markdown = fileImport ? source : Path.Combine(source, "SKILL.md");
            if (!File.Exists(markdown) || new FileInfo(markdown).Length > 65536)
                throw new InvalidDataException(
                    "Select SKILL.md or a folder containing it (maximum 64 KiB).");
            if ((File.GetAttributes(markdown) & FileAttributes.ReparsePoint) != 0)
                throw new InvalidDataException("Linked Skill files are unsupported.");
            var text = File.ReadAllText(markdown);
            var match = Regex.Match(text, @"(?m)^name:\s*['""]?([a-z0-9-]+)['""]?\s*$");
            if (!text.StartsWith("---") || !match.Success)
                throw new InvalidDataException(
                    "SKILL.md needs YAML frontmatter with a lowercase name.");
            var name = match.Groups[1].Value;
            var previous = Installed.Find(x => x.name == name);
            if (previous != null && !replace)
                throw new InvalidOperationException(
                    "This Skill is already installed. Update the existing Skill instead.");
            // Updates retain Skill identity for Module preferences and snapshots.
            var id = previous == null ? Guid.NewGuid().ToString("N") : previous.id;
            var destination = Path.Combine(Root, id);
            var stage = Path.Combine(Root,
                id + ".incoming-" + Guid.NewGuid().ToString("N"));
            var backup = Path.Combine(Root,
                id + ".previous-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(stage);
            bool oldMoved = false, newMoved = false, registryChanged = false;
            bool saved = false;
            Skill replacement = null;
            try
            {
                if (fileImport)
                    File.Copy(source, Path.Combine(stage, "SKILL.md"));
                else
                {
                    long bytes = 0;
                    int files = 0;
                    Copy(source, stage, ref bytes, ref files);
                }
                var description = Regex.Match(text,
                    @"(?m)^description:\s*(.+)$").Groups[1].Value;
                replacement = new Skill
                {
                    id = id, name = name, description = description,
                    source = source, version = version,
                    enabled = previous == null ? enable : previous.enabled,
                    installedUtc = previous == null ?
                        DateTime.UtcNow.ToString("o") : previous.installedUtc,
                    lastAttachedUtc = previous == null ? null : previous.lastAttachedUtc
                };
                if (previous != null)
                {
                    if (!Directory.Exists(destination))
                        throw new InvalidDataException(
                            "Installed Skill files are missing; update was not applied.");
                    Directory.Move(destination, backup);
                    oldMoved = true;
                }
                Directory.Move(stage, destination);
                newMoved = true;

                if (previous != null) Installed.Remove(previous);
                Installed.Add(replacement);
                registryChanged = true;
                Save();
                saved = true;
            }
            catch
            {
                if (!saved)
                {
                    if (registryChanged)
                    {
                        Installed.Remove(replacement);
                        if (previous != null) Installed.Add(previous);
                    }
                    if (newMoved && Directory.Exists(destination))
                        Directory.Delete(destination, true);
                    if (oldMoved && Directory.Exists(backup))
                        Directory.Move(backup, destination);
                }
                throw;
            }
            finally
            {
                if (Directory.Exists(stage)) Directory.Delete(stage, true);
            }

            // Updates keep the old source as a recoverable archive.
            if (oldMoved && Directory.Exists(backup))
            {
                try
                {
                    var updated = Path.Combine(Root, "updated");
                    Directory.CreateDirectory(updated);
                    Directory.Move(backup, Path.Combine(updated,
                        id + "-" + DateTime.UtcNow.Ticks));
                }
                catch (IOException)
                {
                    // Previous copy remains alongside the registry, not deleted.
                }
                catch (UnauthorizedAccessException)
                {
                    // Previous copy remains recoverable; new install is valid.
                }
            }
        }
        private static void Copy(string source, string destination, ref long bytes, ref int count)
        {
            if ((File.GetAttributes(source) & FileAttributes.ReparsePoint) != 0) throw new InvalidDataException("Linked skill directories are unsupported.");
            foreach (var file in Directory.GetFiles(source))
            {
                var info = new FileInfo(file);
                if ((info.Attributes & FileAttributes.ReparsePoint) != 0) throw new InvalidDataException("Linked skill files are unsupported.");
                bytes += info.Length; count++;
                if (bytes > 20000000 || count > 500) throw new InvalidDataException("Skill exceeds import limits (20 MB / 500 files).");
                File.Copy(file, Path.Combine(destination, info.Name));
            }
            foreach (var directory in Directory.GetDirectories(source))
            {
                if (Path.GetFileName(directory) == ".git") continue;
                var next = Path.Combine(destination, Path.GetFileName(directory));
                Directory.CreateDirectory(next); Copy(directory, next, ref bytes, ref count);
            }
        }
        public static void Uninstall(Skill skill)
        {
            var archived = Path.Combine(Root, "uninstalled");
            Directory.CreateDirectory(archived);
            Directory.Move(Path.Combine(Root, skill.id), Path.Combine(archived, skill.id + "-" + DateTime.UtcNow.Ticks));
            Installed.Remove(skill); Save();
        }
    }
}
