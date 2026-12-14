using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Compilation;

namespace Game.Editor
{
    /// <summary>
    /// Where the shell lives: <c>Assets/Game/Shell</c> in its own repository, <c>Packages/com.unityarchitect.shell</c>
    /// when a game installs it. Editor tools use these instead of fixed paths so they work in both.
    /// </summary>
    public static class GameShellPaths
    {
        private const string ShellAssembly = "UnityArchitect.Game";
        private const string ProjectsFolder = "Assets/Game";
        private const string FrameworkSourceFolder = "Assets/UnityArchitect";

        /// <summary>The shell's root folder, found from its assembly definition.</summary>
        public static string Root
        {
            get
            {
                string asmdef = CompilationPipeline.GetAssemblyDefinitionFilePathFromAssemblyName(ShellAssembly);
                return string.IsNullOrEmpty(asmdef)
                    ? ProjectsFolder + "/Shell"
                    : Path.GetDirectoryName(asmdef)?.Replace('\\', '/');
            }
        }

        public static string PersistentScene => Root + "/Persistent/Scenes/Persistent.unity";

        /// <summary>The game projects and the shell, for searches over game content.</summary>
        public static string[] GameFolders => Existing(ProjectsFolder, Root);

        /// <summary>The framework source (core repository only), the game projects and the shell.</summary>
        public static string[] SourceFolders => Existing(FrameworkSourceFolder, ProjectsFolder, Root);

        private static string[] Existing(params string[] folders)
        {
            var result = new List<string>();
            foreach (string folder in folders)
            {
                bool covered = result.Exists(parent => folder == parent || folder.StartsWith(parent + "/"));
                if (!covered && AssetDatabase.IsValidFolder(folder))
                {
                    result.Add(folder);
                }
            }

            return result.ToArray();
        }
    }
}
