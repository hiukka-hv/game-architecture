using System;
using System.Collections.Generic;

namespace Game.Editor
{
    internal enum GameSetupKind
    {
        Example,
        Template,
        Shell,
        Package,
    }

    /// <summary>
    /// One asset Game Setup can copy into a game: where it lives, which group lists it, where its copy goes and the
    /// other sources it references, which a copy brings along.
    /// </summary>
    internal sealed class GameSetupSource
    {
        public GameSetupSource(string guid, string path, GameSetupKind kind, string label, string root,
            string targetFolder, string prefix, bool selectedByDefault)
        {
            Guid = guid;
            Path = path;
            Kind = kind;
            Label = label;
            Root = root;
            TargetFolder = targetFolder;
            Prefix = prefix;
            SelectedByDefault = selectedByDefault;
        }

        public string Guid { get; }
        public string Path { get; }
        public GameSetupKind Kind { get; }

        /// <summary>The group it is listed under, such as "Example: Mission".</summary>
        public string Label { get; }

        /// <summary>The folder its path is taken relative to, ending in '/'.</summary>
        public string Root { get; }

        /// <summary>The game's folder its copy goes into, such as "Gameplay" or "Shared/Configs".</summary>
        public string TargetFolder { get; }

        /// <summary>The name part a copy replaces with the game's name, such as an example's "Mission".</summary>
        public string Prefix { get; }

        public bool SelectedByDefault { get; }

        /// <summary>A config the game's feature set lists in Configs, in place of the template's or the shell's.</summary>
        public bool IsConfigRoot { get; set; }

        /// <summary>The GUIDs of the other sources this one references.</summary>
        public List<string> Dependencies { get; } = new List<string>();

        public string Name => System.IO.Path.GetFileNameWithoutExtension(Path);

        public string CopyName(string game)
        {
            if (!string.IsNullOrEmpty(Prefix) && Name.StartsWith(Prefix, StringComparison.Ordinal))
            {
                return game + Name.Substring(Prefix.Length);
            }

            return Name.StartsWith(game, StringComparison.Ordinal) ? Name : game + Name;
        }

        /// <summary>Where the copy goes: the same folders under the game's, with the game's name.</summary>
        public string TargetPath(string game)
        {
            string relative = Path.Substring(Root.Length);
            string folder = System.IO.Path.GetDirectoryName(relative)?.Replace('\\', '/');
            string extension = System.IO.Path.GetExtension(Path);
            string parent = $"Assets/Game/{game}/{TargetFolder}";
            if (!string.IsNullOrEmpty(folder))
            {
                parent += "/" + folder;
            }

            return $"{parent}/{CopyName(game)}{extension}";
        }
    }
}
