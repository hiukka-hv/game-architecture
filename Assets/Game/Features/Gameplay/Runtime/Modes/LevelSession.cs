using System;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Systems.LevelFlow;
using UnityEngine;

namespace Game.Gameplay
{
    /// <summary>
    /// One attempt of a level: its run, the loaded level instance and the way to report the outcome. Created by
    /// the base flow for each attempt and kept across revival; main thread only.
    /// </summary>
    public sealed class LevelSession
    {
        private readonly Func<Guid, Task<bool>> _reportWin;
        private readonly Func<Guid, bool> _reportLose;

        internal LevelSession(
            LevelRun run, GameObject level, Func<Guid, Task<bool>> reportWin, Func<Guid, bool> reportLose)
        {
            Run = run ?? throw new ArgumentNullException(nameof(run));
            Level = level ? level : throw new ArgumentNullException(nameof(level));
            _reportWin = reportWin;
            _reportLose = reportLose;
        }

        public LevelRun Run { get; }
        public GameObject Level { get; }
        public string ModeId => Run.Selection.ModeId;
        public int LevelNumber => Run.Selection.Number;

        /// <summary>Saves the win; false when the attempt is no longer playing. A failed save stays pending.</summary>
        public Task<bool> ReportWinAsync()
        {
            return _reportWin(Run.Id);
        }

        /// <summary>Ends the attempt as lost, or offers revival when the mode allows it.</summary>
        public bool ReportLose()
        {
            return _reportLose(Run.Id);
        }

        /// <summary>Finds a required component in the level, naming the level when it is missing.</summary>
        public T Require<T>() where T : class
        {
            return Level.GetComponentInChildren<T>(true) ?? throw new InvalidOperationException(
                $"Level '{Level.name}' for mode '{ModeId}' requires a {typeof(T).Name}.");
        }
    }
}
