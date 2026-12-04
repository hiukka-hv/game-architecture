using System;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Platforms.Unity.LevelFlow;
using UnityArchitect.Platforms.Unity.Resource;
using UnityArchitect.Systems.LevelFlow;
using UnityEngine;

namespace Game.Gameplay
{
    /// <summary>
    /// The base level flow: loads the level prefab under the level root, binds the level's session receivers and
    /// runs the chosen <see cref="LevelMode"/>. Owned by the gameplay route; main thread only.
    /// </summary>
    public sealed class GameplayLevelFlow : AddressableLevelFlowBase
    {
        private readonly LevelMode _mode;
        private readonly Revive _revive;

        public GameplayLevelFlow(
            LevelMode mode, ILevelProgression progression, IUnityResourceService resources, Transform levelRoot)
            : this(mode, progression, resources, levelRoot, new Revive())
        {
        }

        private GameplayLevelFlow(LevelMode mode, ILevelProgression progression, IUnityResourceService resources,
            Transform levelRoot, Revive revive)
            : base(progression, resources, levelRoot, revive)
        {
            _mode = mode ?? throw new ArgumentNullException(nameof(mode));
            _revive = revive;
            _revive.Flow = this;
        }

        public LevelSession Session { get; private set; }

        protected override async Task ConfigureLevelAsync(LevelRun run, GameObject instance, CancellationToken token)
        {
            Session = new LevelSession(run, instance, runId => ReportWinAsync(runId), ReportLose);
            foreach (ILevelSessionReceiver receiver in instance.GetComponentsInChildren<ILevelSessionReceiver>(true))
            {
                receiver.Bind(Session);
            }

            await _mode.PrepareAsync(Session, token);
        }

        protected override void BeginGameplay(LevelRun run)
        {
            _mode.Begin(Session);
        }

        protected override async Task UnbindLevelAsync(LevelRun run, GameObject instance)
        {
            LevelSession session = Session;
            Session = null;
            if (session == null)
            {
                return;
            }

            try
            {
                await _mode.ReleaseAsync(session);
            }
            finally
            {
                foreach (ILevelSessionReceiver receiver in
                         instance.GetComponentsInChildren<ILevelSessionReceiver>(true))
                {
                    receiver.Unbind(session);
                }
            }
        }

        // Forwards revival to the mode for the session of the current run.
        private sealed class Revive : ILevelRevive
        {
            public GameplayLevelFlow Flow { get; set; }

            public bool CanRevive(LevelRun run)
            {
                return Flow.Session != null && Flow._mode.CanRevive(Flow.Session);
            }

            public Task<bool> TryReviveAsync(LevelRun run, CancellationToken cancellationToken)
            {
                return Flow.Session != null
                    ? Flow._mode.TryReviveAsync(Flow.Session, cancellationToken)
                    : Task.FromResult(false);
            }
        }
    }
}
