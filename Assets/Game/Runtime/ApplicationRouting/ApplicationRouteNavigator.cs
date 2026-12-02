using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.ExceptionServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Game.Loading;
using UnityArchitect.Core.Application;
using UnityArchitect.Platforms.Unity.Bootstrap;
using UnityArchitect.Platforms.Unity.Resource;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Platforms.Unity.Transition;
using UnityArchitect.Systems.Input;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Scene;
using UnityArchitect.Systems.Time;

namespace Game.ApplicationRouting
{
    internal sealed partial class ApplicationRouteNavigator :
        IApplicationRouteNavigator,
        IApplicationRouteRestart,
        IApplicationRouteStartup,
        IApplicationShutdownHandler,
        IUnityApplicationShutdownPreparation,
        IShutdownCleanupState,
        IDisposable
    {
        private readonly ApplicationRoutingConfig _config;
        private readonly ISceneService _scenes;
        private readonly ITransitionService _transitions;
        private readonly TransitionConfig _transitionConfig;
        private readonly IInputService _input;
        private readonly IGameClock _gameClock;
        private readonly ILoadingFlow _loading;
        private readonly ILogService _logging;
        private readonly IApplicationRouteContributor[] _contributors;
        private readonly IUnityAssetMemory _assetMemory;
        private readonly Dictionary<ApplicationRoute, RouteState> _states = new Dictionary<ApplicationRoute, RouteState>();
        private readonly SemaphoreSlim _operationGate = new SemaphoreSlim(1, 1);
        private readonly CancellationTokenSource _shutdownSource = new CancellationTokenSource();
        private readonly object _lifecycleLock = new object();
        private readonly List<Exception> _cleanupFailures = new List<Exception>();

        private bool _initialRouteHandoffCompleted;
        private ExceptionDispatchInfo _initialRouteHandoffFailure;
        private Task _shutdownTask;
        private Task _shutdownPreparationTask;
        private int _pendingOperationCount;
        private TaskCompletionSource<bool> _operationsDrained;
        private volatile bool _hasPendingCleanup;
        private bool _shutdownCancellationIssued;
        private bool _isNavigating;
        private bool _disposed;
        private ApplicationRoute[] _restartRoutes;
        private GameScene _restartLoadingScene;
        private Func<CancellationToken, UniTask> _replaceSession;
        private IInputSuspensionHandle _restartInput;
        private IGamePauseHandle _restartPause;

        public ApplicationRoute CurrentRoute { get; private set; }

        public bool IsNavigating => _isNavigating;
        public bool IsRestartPending => _restartRoutes != null;

        public bool HasPendingCleanup => _hasPendingCleanup;

        public ApplicationRoute InitialRoute => _config.InitialRoute;

        public ApplicationRouteNavigator(
            ApplicationRoutingConfig config,
            ISceneService scenes,
            ITransitionService transitions,
            TransitionConfig transitionConfig,
            IInputService input,
            ILoadingFlow loading,
            IReadOnlyList<IApplicationRouteContributor> contributors,
            ILogService logging,
            IGameClock gameClock,
            IUnityAssetMemory assetMemory = null)
        {
            _assetMemory = assetMemory;
            _config = config
                ?? throw new ArgumentNullException(nameof(config));
            _scenes = scenes
                ?? throw new ArgumentNullException(nameof(scenes));
            _transitions = transitions
                ?? throw new ArgumentNullException(nameof(transitions));
            _transitionConfig = transitionConfig
                ?? throw new ArgumentNullException(nameof(transitionConfig));
            _input = input
                ?? throw new ArgumentNullException(nameof(input));
            _gameClock = gameClock ?? throw new ArgumentNullException(nameof(gameClock));
            _loading = loading
                ?? throw new ArgumentNullException(nameof(loading));
            _logging = logging
                ?.For<ApplicationRouteNavigator>()
                ?? throw new ArgumentNullException(nameof(logging));
            _contributors = CopyAndSortContributors(contributors);

            _config.Validate();
        }

        // Runs in the covered cleanup stage, after the exited route scene is
        // released and before reveal: its assets can stay in memory while their
        // bundle remains open, and the unload hitch is hidden by the cover.

        // Callers may hold a bundle copy of a registered route; everything after this point (route states,
        // contributors, CurrentRoute) compares by reference against the registered instance.

        private static IApplicationRouteContributor[]
            CopyAndSortContributors(IReadOnlyList<IApplicationRouteContributor> contributors)
        {
            if (contributors == null)
            {
                throw new ArgumentNullException(nameof(contributors));
            }

            IApplicationRouteContributor[] result = new IApplicationRouteContributor[contributors.Count];

            for (int index = 0; index < contributors.Count; index++)
            {
                result[index] = contributors[index]
                    ?? throw new ArgumentException(
                        $"Route contributor at index {index} is null.",
                        nameof(contributors));
            }

            for (int index = 1; index < result.Length; index++)
            {
                IApplicationRouteContributor value = result[index];
                int insertionIndex = index - 1;

                while (insertionIndex >= 0 &&
                       result[insertionIndex].Order > value.Order)
                {
                    result[insertionIndex + 1] = result[insertionIndex];
                    insertionIndex--;
                }

                result[insertionIndex + 1] = value;
            }

            return result;
        }
    }
}
