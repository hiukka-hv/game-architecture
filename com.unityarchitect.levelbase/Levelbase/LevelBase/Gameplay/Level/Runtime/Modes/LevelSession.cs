using System;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Systems.LevelFlow;
using UnityEngine;

namespace Game.Gameplay
{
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

        public GameplaySceneContext Scene { get; }

        public IServiceProvider Services { get; }
        public string ModeId => Run.Selection.ModeId;
        public int LevelNumber => Run.Selection.Number;

        public Task<bool> ReportWinAsync()
        {
            return _reportWin(Run.Id);
        }

        public string LoseReason { get; private set; } = string.Empty;

        public bool ReportLose()
        {
            return ReportLose(null);
        }

        public bool ReportLose(string reason)
        {
            LoseReason = reason ?? string.Empty;
            return _reportLose(Run.Id);
        }

        public Task<bool> ReviveAsync()
        {
            return _revive != null ? _revive(Run.Id) : Task.FromResult(false);
        }

        public bool DeclineRevive()
        {
            return _declineRevive != null && _declineRevive(Run.Id);
        }

        public T GetService<T>() where T : class
        {
            return Services?.GetService(typeof(T)) as T ?? throw new InvalidOperationException(
                $"Mode '{ModeId}' requires the service {typeof(T).Name}.");
        }

        public T Require<T>() where T : class
        {
            return Level.GetComponentInChildren<T>(true) ?? throw new InvalidOperationException(
                $"Level '{Level.name}' for mode '{ModeId}' requires a {typeof(T).Name}.");
        }
    }
}
