using System;
using System.Threading;
using Game.ApplicationRouting;
using UnityArchitect.Platforms.Unity.MVP;
using UnityArchitect.Systems.Input;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Presentation;

namespace Game.Gameplay
{
    public sealed class GameplayPresenter : Presenter<IGameplayView>
    {
        private readonly IApplicationRouteNavigator _routeNavigator;
        private readonly IGameplayRouteHost _routeHost;
        private readonly GameplaySceneContext _sceneContext;
        private readonly ApplicationRoute _returnRoute;
        private readonly IInputService _input;
        private readonly IInputAction _returnAction;
        private readonly ILogService _logging;
        private readonly string _inputMapId;
        private readonly AsyncInteractionGate _interactionGate =
            new AsyncInteractionGate();
        private readonly CancellationTokenSource _lifetimeSource =
            new CancellationTokenSource();

        private IInputMapHandle _inputMapHandle;

        internal GameplayPresenter(
            IGameplayView view,
            GameplaySceneContext sceneContext,
            IApplicationRouteNavigator routeNavigator,
            IGameplayRouteHost routeHost,
            IInputService input,
            ILogService logging,
            GameplayConfig config)
            : base(view)
        {
            _routeNavigator = routeNavigator
                ?? throw new ArgumentNullException(nameof(routeNavigator));
            _sceneContext = sceneContext
                ?? throw new ArgumentNullException(nameof(sceneContext));
            _routeHost = routeHost
                ?? throw new ArgumentNullException(nameof(routeHost));
            _input = input
                ?? throw new ArgumentNullException(nameof(input));
            _logging = logging
                ?.For<GameplayPresenter>()
                ?? throw new ArgumentNullException(nameof(logging));

            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            _inputMapId = config.GameplayInputMapId;
            _returnRoute = config.ReturnRoute;
            _returnAction = _input
                .GetMap(_inputMapId)
                .GetAction(config.ReturnToMenuActionId);
        }

        protected override void OnInitialize()
        {
            View.SetReturnToMenuBusy(false);
            View.SetReturnToMenuInteractable(true);
            _routeHost.Attach(View, _sceneContext);
        }

        protected override void OnActivate()
        {
            View.ReturnToMenuRequested += OnReturnToMenuRequested;
            _returnAction.Performed += OnReturnToMenuRequested;
            _inputMapHandle = _input.AcquireMap(_inputMapId);
        }

        protected override void OnDeactivate()
        {
            View.ReturnToMenuRequested -= OnReturnToMenuRequested;
            _returnAction.Performed -= OnReturnToMenuRequested;
            ReleaseInputMap();
            View.SetReturnToMenuBusy(false);
        }

        protected override void OnDispose()
        {
            View.ReturnToMenuRequested -= OnReturnToMenuRequested;
            _returnAction.Performed -= OnReturnToMenuRequested;
            ReleaseInputMap();
            _routeHost.Detach(View, _sceneContext);
            _lifetimeSource.Cancel();
            _lifetimeSource.Dispose();
            _interactionGate.Dispose();
            View.SetReturnToMenuBusy(false);
        }

        private async void OnReturnToMenuRequested()
        {
            if (!_interactionGate.TryEnter(out IDisposable lease))
            {
                return;
            }

            using (lease)
            {
                try
                {
                    View.SetReturnToMenuBusy(true);
                    await _routeNavigator.NavigateAsync(
                        _returnRoute,
                        _lifetimeSource.Token);
                }
                catch (OperationCanceledException)
                    when (_lifetimeSource.IsCancellationRequested)
                {
                }
                catch (Exception exception)
                {
                    _logging.Error(
                        $"Leaving gameplay for route " +
                        $"'{_returnRoute.Id}' failed.",
                        exception);
                }
                finally
                {
                    if (!IsDisposed)
                    {
                        View.SetReturnToMenuBusy(false);
                    }
                }
            }
        }

        private void ReleaseInputMap()
        {
            _inputMapHandle?.Dispose();
            _inputMapHandle = null;
        }
    }
}
