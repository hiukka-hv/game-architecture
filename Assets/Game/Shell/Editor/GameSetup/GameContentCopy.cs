using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;

namespace Game.Editor
{
    internal sealed class GameContentCopy
    {
        private const string MetaExtension = ".meta";

        private readonly List<string> _written = new List<string>();

        public List<string> Kept { get; } = new List<string>();

        public int Copied { get; private set; }

        internal void Add(string sampleFolder, string gameFolder)
        {
            string root = Path.GetFullPath(sampleFolder);
            foreach (string source in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
                         .Where(file => !file.EndsWith(MetaExtension, StringComparison.Ordinal))
                         .OrderBy(file => file, StringComparer.Ordinal))
            {
                string target = gameFolder + source.Substring(root.Length).Replace('\\', '/');
                if (File.Exists(target) || IsInProject(source + MetaExtension))
                {
                    Kept.Add(target);
                    continue;
                }

                Directory.CreateDirectory(Path.GetDirectoryName(target) ?? gameFolder);
                Write(source, target);
                if (File.Exists(source + MetaExtension))
                {
                    Write(source + MetaExtension, target + MetaExtension);
                }

                Copied++;
            }
        }

        internal void Undo()
        {
            foreach (string file in _written)
            {
                File.Delete(file);
            }

            _written.Clear();
            Copied = 0;
        }

        private void Write(string source, string target)
        {
            _written.Add(target);
            File.Copy(source, target);
        }

        private static bool IsInProject(string metaFile)
        {
            if (!File.Exists(metaFile))
            {
                return false;
            }

            string line = File.ReadLines(metaFile)
                .FirstOrDefault(text => text.StartsWith("guid: ", StringComparison.Ordinal));
            string path = line == null ? null : AssetDatabase.GUIDToAssetPath(line.Substring("guid: ".Length).Trim());
            return !string.IsNullOrEmpty(path) && File.Exists(path);
        }
    }
}
