using System;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Platforms.Unity.LevelFlow;
using UnityArchitect.Platforms.Unity.Resource;
using UnityArchitect.Systems.LevelFlow;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Gameplay
{
    /// <summary>
    /// The base level flow: loads the level prefab under the level root, binds the level's session receivers and
    /// runs the chosen <see cref="LevelMode"/>. Owned by the gameplay route; main thread only.
    /// </summary>
    public sealed partial class GameplayLevelFlow : AddressableLevelFlowBase
    {
        private readonly LevelMode _mode;
        private readonly GameplaySceneContext _scene;
        private readonly IServiceProvider _services;
        private readonly Action<CancellationToken> _verify;
        private GameObject _boundLevel;
        private Guid _endedRunId;
        private string _leaveResult = LevelResult.Quit;

        public GameplayLevelFlow(
            LevelMode mode,
            ILevelProgression progression,
            IUnityResourceService resources,
            Transform levelRoot,
            GameplaySceneContext scene = null,
            IServiceProvider services = null,
            Action<CancellationToken> verify = null)
            : this(mode, progression, resources, levelRoot, new Revive(), scene, services, verify)
        {
        }

        private GameplayLevelFlow(LevelMode mode, ILevelProgression progression, IUnityResourceService resources,
            Transform levelRoot, Revive revive, GameplaySceneContext scene, IServiceProvider services,
            Action<CancellationToken> verify)
            : base(progression, resources, levelRoot, revive)
        {
            _mode = mode ?? throw new ArgumentNullException(nameof(mode));
            _scene = scene;
            _services = services;
            _verify = verify;
            _campaign = progression as ILevelCampaign;
            _prefabs = new LevelPrefabCache(
                services?.GetService(typeof(UnityArchitect.Systems.Resource.IResourceService))
                    as UnityArchitect.Systems.Resource.IResourceService);
            revive.Flow = this;
        }

        public LevelMode Mode => _mode;
        public LevelSession Session { get; private set; }

        public event Action<LevelSession> LevelStarted;

        public event Action<LevelSession> LevelBegun;

        public event Action<LevelSession, string> LevelEnded;

        public async Task<bool> ReplayAsync(CancellationToken token = default)
        {
            _leaveResult = LevelResult.Replay;
            try
            {
                return await RetryAsync(token);
            }
            finally
            {
                _leaveResult = LevelResult.Quit;
            }
        }

        protected override bool HasPendingUnbind => Session != null && _mode.HasPendingCleanup;

        protected override async Task ConfigureLevelAsync(LevelRun run, GameObject instance, CancellationToken token)
        {
            _verify?.Invoke(token);
            KeepInGameplayScene(instance);
            // The scene's services answer first (its popup service knows the mode's popup routes), then the
            // application's and the shared ones.
            IServiceProvider services = _scene != null && _scene.SceneServices != null
                ? new GameplayServices(_services, _scene.SceneServices)
                : _services;
            Session = new LevelSession(run, instance, _scene, services, ReportWinAndSettleAsync, ReportLoseAndSettle,
                ReviveRunAsync, DeclineReviveAndSettle);
            _boundLevel = instance;
            foreach (ILevelSessionReceiver receiver in instance.GetComponentsInChildren<ILevelSessionReceiver>(true))
            {
                receiver.Bind(Session);
            }

            await _mode.PrepareAsync(Session, token);
            _verify?.Invoke(token);
        }

        protected override void BeginGameplay(LevelRun run)
        {
            RaiseStarted();
            _mode.Begin(Session);
            LevelBegun?.Invoke(Session);
            KeepPlaying(run);
            PreloadNext(run);
        }

        protected override async Task UnbindLevelAsync(LevelRun run, GameObject instance)
        {
            LevelSession session = Session;
            if (session == null)
            {
                return;
            }

            RaiseEnded(State == LevelFlowState.Lost || State == LevelFlowState.AwaitingRevive
                ? LevelResult.Lose : _leaveResult);
            UnbindReceivers(session);
            try
            {
                await _mode.ReleaseAsync(session);
            }
            finally
            {
                if (!_mode.HasPendingCleanup)
                {
                    Session = null;
                }
            }
        }

        private void RaiseStarted()
        {
            _endedRunId = Guid.Empty;
            LevelStarted?.Invoke(Session);
        }

        private void RaiseEnded(string result)
        {
            LevelSession session = Session;
            if (session == null || _endedRunId == session.Run.Id)
            {
                return;
            }

            _endedRunId = session.Run.Id;
            LevelEnded?.Invoke(session, result);
        }

        // A world level has no parent, so Unity puts it in whichever scene is active while the route prepares,
        // which navigation may unload. Move it into the gameplay scene so it lives as long as the route.
        private void KeepInGameplayScene(GameObject instance)
        {
            if (instance.transform.parent == null && _scene != null && _scene.gameObject.scene.IsValid() &&
                instance.scene != _scene.gameObject.scene)
            {
                SceneManager.MoveGameObjectToScene(instance, _scene.gameObject.scene);
            }
        }

        private void UnbindReceivers(LevelSession session)
        {
            GameObject level = _boundLevel;
            _boundLevel = null;
            if (level == null)
            {
                return;
            }

            foreach (ILevelSessionReceiver receiver in level.GetComponentsInChildren<ILevelSessionReceiver>(true))
            {
                receiver.Unbind(session);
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
