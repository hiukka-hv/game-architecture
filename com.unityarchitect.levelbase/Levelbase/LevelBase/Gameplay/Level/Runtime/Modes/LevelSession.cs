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
        private readonly Func<Guid, Task<bool>> _revive;
        private readonly Func<Guid, bool> _declineRevive;

        internal LevelSession(LevelRun run, GameObject level, GameplaySceneContext scene, IServiceProvider services,
            Func<Guid, Task<bool>> reportWin, Func<Guid, bool> reportLose,
            Func<Guid, Task<bool>> revive = null, Func<Guid, bool> declineRevive = null)
        {
            _revive = revive;
            _declineRevive = declineRevive;
            Scene = scene;
            Services = services;
            Run = run ?? throw new ArgumentNullException(nameof(run));
            Level = level ? level : throw new ArgumentNullException(nameof(level));
            _reportWin = reportWin;
            _reportLose = reportLose;
        }

        public LevelRun Run { get; }
        public GameObject Level { get; }

        /// <summary>The gameplay scene roots; null when the flow runs without a scene (isolated tests).</summary>
        public GameplaySceneContext Scene { get; }

        /// <summary>Application services for the mode; null when the flow runs without them.</summary>
        public IServiceProvider Services { get; }
        public string ModeId => Run.Selection.ModeId;
        public int LevelNumber => Run.Selection.Number;

        /// <summary>Saves the win; false when the attempt is no longer playing. A failed save stays pending.</summary>
        public Task<bool> ReportWinAsync()
        {
            return _reportWin(Run.Id);
        }

        /// <summary>Why the attempt was last reported lost, such as <c>out_of_time</c>; empty when not given.</summary>
        public string LoseReason { get; private set; } = string.Empty;

        /// <summary>Ends the attempt as lost, or offers revival when the mode allows it.</summary>
        public bool ReportLose()
        {
            return ReportLose(null);
        }

        /// <summary>Ends the attempt as lost, or offers revival, and records why for analytics.</summary>
        /// <param name="reason">A lowercase snake_case reason such as <c>out_of_time</c> or <c>no_moves</c>.</param>
        public bool ReportLose(string reason)
        {
            LoseReason = reason ?? string.Empty;
            return _reportLose(Run.Id);
        }

        /// <summary>
        /// For the mode's own revive popup, while the attempt awaits revival: resumes it through the mode's
        /// <c>TryReviveAsync</c>; false when nothing awaits revival or the mode could not restore the attempt.
        /// </summary>
        public Task<bool> ReviveAsync()
        {
            return _revive != null ? _revive(Run.Id) : Task.FromResult(false);
        }

        /// <summary>
        /// For the mode's own revive popup: gives up the revival, so the loss settles and its result popup shows;
        /// false when nothing awaits revival.
        /// </summary>
        public bool DeclineRevive()
        {
            return _declineRevive != null && _declineRevive(Run.Id);
        }

        /// <summary>Resolves a service the mode cannot run without, naming the mode when it is missing.</summary>
        public T GetService<T>() where T : class
        {
            return Services?.GetService(typeof(T)) as T ?? throw new InvalidOperationException(
                $"Mode '{ModeId}' requires the service {typeof(T).Name}.");
        }

        /// <summary>Finds a required component in the level, naming the level when it is missing.</summary>
        public T Require<T>() where T : class
        {
            return Level.GetComponentInChildren<T>(true) ?? throw new InvalidOperationException(
                $"Level '{Level.name}' for mode '{ModeId}' requires a {typeof(T).Name}.");
        }
    }
}
