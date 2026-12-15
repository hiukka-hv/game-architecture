using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>
    /// What Game Setup copied into one game: for each source asset of a template, an example or the shell, the copy it
    /// made and the content hashes of both at that moment. Kept in the game's Editor folder and committed with it, so
    /// a later run tells copies the game edited from sources the template updated, and never copies twice.
    /// </summary>
    public sealed class GameSetupRecord : ScriptableObject
    {
        [Serializable]
        public sealed class Entry
        {
            [SerializeField]
            private string sourceGuid;

            [SerializeField]
            private string copyGuid;

            [SerializeField]
            private string sourceHash;

            [SerializeField]
            private string copyHash;

            public Entry(string sourceGuid, string copyGuid, string sourceHash, string copyHash)
            {
                this.sourceGuid = sourceGuid;
                this.copyGuid = copyGuid;
                this.sourceHash = sourceHash;
                this.copyHash = copyHash;
            }

            public string SourceGuid => sourceGuid;
            public string CopyGuid => copyGuid;
            public string SourceHash => sourceHash;
            public string CopyHash => copyHash;
        }

        [SerializeField]
        private List<Entry> entries = new List<Entry>();

        public IReadOnlyList<Entry> Entries => entries;

        public Entry Find(string sourceGuid)
        {
            return entries.Find(entry => string.Equals(entry.SourceGuid, sourceGuid, StringComparison.Ordinal));
        }

        /// <summary>Adds the entry for its source, or replaces the one already there.</summary>
        public void Set(Entry entry)
        {
            if (entry == null)
            {
                throw new ArgumentNullException(nameof(entry));
            }

            int index = entries.FindIndex(existing =>
                string.Equals(existing.SourceGuid, entry.SourceGuid, StringComparison.Ordinal));
            if (index < 0)
            {
                entries.Add(entry);
            }
            else
            {
                entries[index] = entry;
            }
        }
    }
}
