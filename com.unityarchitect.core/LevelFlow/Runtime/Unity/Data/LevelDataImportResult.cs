using System.Collections.Generic;

namespace UnityArchitect.Platforms.Unity.LevelFlow
{
    /// <summary>What an import changed. Keys the level has no object for are reported, never fatal.</summary>
    public sealed class LevelDataImportResult
    {
        public int Applied { get; internal set; }

        /// <summary>Keys in the file with no participant in the level.</summary>
        public List<string> UnknownKeys { get; } = new List<string>();

        /// <summary>Participants the file does not mention; they keep the prefab's values.</summary>
        public List<string> NotInFile { get; } = new List<string>();

        public List<string> Errors { get; } = new List<string>();

        public bool Succeeded => Errors.Count == 0;
    }
}
