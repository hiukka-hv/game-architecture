using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.Bootstrap;
using UnityEditor;
using UnityEngine;

namespace Game.Editor
{
    internal enum GameSetupState
    {
        /// <summary>Never copied: the only state Create writes.</summary>
        Missing,

        /// <summary>Copied, and neither side changed since.</summary>
        Unchanged,

        /// <summary>The game edited its copy; the source did not change. Left alone.</summary>
        GameEdited,

        /// <summary>The source changed and the copy did not: Replace can bring the update in.</summary>
        TemplateUpdated,

        /// <summary>Both changed: Replace would drop the game's edits, so it asks first.</summary>
        BothChanged,

        /// <summary>Copied once, and the game deleted its copy since. Copy Again makes a new one.</summary>
        CopyDeleted,

        /// <summary>The game's feature set already lists a config of this type, made by hand.</summary>
        GameHasOwn,

        /// <summary>A file already sits where the copy would go, and the record does not know it. Never overwritten.</summary>
        NameTaken,
    }

    /// <summary>One source and what it is to the game now.</summary>
    internal sealed class GameSetupRow
    {
        public GameSetupRow(GameSetupSource source, GameSetupState state, string copyPath, GameSetupRecord.Entry entry)
        {
            Source = source;
            State = state;
            CopyPath = copyPath;
            Entry = entry;
            Selected = source.SelectedByDefault && state == GameSetupState.Missing;
        }

        public GameSetupSource Source { get; }
        public GameSetupState State { get; }

        /// <summary>The copy's path: the recorded copy, or where a new one would go.</summary>
        public string CopyPath { get; }

        public GameSetupRecord.Entry Entry { get; }
        public bool Selected { get; set; }
    }

    /// <summary>Works out each source's state from the game's record, the files on disk and the game's feature set.</summary>
    internal static class GameSetupPlanner
    {
        internal static string RecordPath(string game)
        {
            return $"Assets/Game/{game}/Editor/{game}GameSetupRecord.asset";
        }

        internal static List<GameSetupRow> Plan(IEnumerable<GameSetupSource> sources, string game,
            GameSetupRecord record, IReadOnlyList<ScriptableObject> gameConfigs)
        {
            var configTypes = new List<Type>((gameConfigs ?? Array.Empty<ScriptableObject>())
                .Where(config => config != null).Select(config => config.GetType()));
            return sources.Select(source => RowOf(source, game, record, configTypes)).ToList();
        }

        private static GameSetupRow RowOf(GameSetupSource source, string game, GameSetupRecord record,
            IReadOnlyList<Type> configTypes)
        {
            GameSetupRecord.Entry entry = record != null ? record.Find(source.Guid) : null;
            if (entry != null)
            {
                string copyPath = AssetDatabase.GUIDToAssetPath(entry.CopyGuid);
                if (string.IsNullOrEmpty(copyPath) || !File.Exists(copyPath))
                {
                    return new GameSetupRow(source, GameSetupState.CopyDeleted, source.TargetPath(game), entry);
                }

                return new GameSetupRow(source, StateOf(source, copyPath, entry), copyPath, entry);
            }

            string target = source.TargetPath(game);
            if (File.Exists(target) || Directory.Exists(target))
            {
                return new GameSetupRow(source, GameSetupState.NameTaken, target, null);
            }

            Type type = AssetDatabase.GetMainAssetTypeAtPath(source.Path);
            bool owned = source.IsConfigRoot && type != null && configTypes.Any(type.IsAssignableFrom);
            return new GameSetupRow(source, owned ? GameSetupState.GameHasOwn : GameSetupState.Missing, target, null);
        }

        private static GameSetupState StateOf(GameSetupSource source, string copyPath, GameSetupRecord.Entry entry)
        {
            bool sourceChanged = GameSetupFiles.HashOfAsset(source.Path) != entry.SourceHash;
            bool copyChanged = GameSetupFiles.HashOfAsset(copyPath) != entry.CopyHash;
            if (sourceChanged)
            {
                return copyChanged ? GameSetupState.BothChanged : GameSetupState.TemplateUpdated;
            }

            return copyChanged ? GameSetupState.GameEdited : GameSetupState.Unchanged;
        }

        /// <summary>
        /// The rows Create writes: the selected Missing rows and every Missing source they reach. A source in another
        /// state is never written by Create.
        /// </summary>
        internal static List<GameSetupRow> ToCreate(IReadOnlyList<GameSetupRow> rows)
        {
            Dictionary<string, GameSetupRow> byGuid = rows.ToDictionary(row => row.Source.Guid, StringComparer.Ordinal);
            var chosen = new List<GameSetupRow>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var pending = new Stack<GameSetupRow>(rows.Where(row => row.Selected && row.State == GameSetupState.Missing));
            while (pending.Count > 0)
            {
                GameSetupRow row = pending.Pop();
                if (!seen.Add(row.Source.Guid))
                {
                    continue;
                }

                chosen.Add(row);
                foreach (string guid in row.Source.Dependencies)
                {
                    if (byGuid.TryGetValue(guid, out GameSetupRow held) && held.State == GameSetupState.Missing)
                    {
                        pending.Push(held);
                    }
                }
            }

            return chosen.OrderBy(row => row.CopyPath, StringComparer.Ordinal).ToList();
        }

        /// <summary>
        /// The GUIDs a copy's references move to: each source the game has a copy of maps to that copy, so a new copy
        /// points at the game's existing ones instead of the template's.
        /// </summary>
        internal static Dictionary<string, string> ExistingCopies(IEnumerable<GameSetupRow> rows)
        {
            var map = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (GameSetupRow row in rows)
            {
                if (row.Entry != null && row.State != GameSetupState.CopyDeleted)
                {
                    map[row.Source.Guid] = row.Entry.CopyGuid;
                }
            }

            return map;
        }
    }
}
