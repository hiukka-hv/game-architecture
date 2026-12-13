using System;
using System.Threading;
using Game.ApplicationRouting;
using UnityArchitect.Platforms.Unity.MVP;
using UnityArchitect.Systems.Input;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Presentation;
using UnityArchitect.Systems.UINavigation;

namespace Game.Gameplay
{
    /// <summary>
    /// The gameplay screen's presenter: attaches the route host and runs the route's own actions (pause, return to
    /// menu) as <see cref="IGameplayControls"/> for the mode HUD's buttons and the return input action.
    /// </summary>
    public sealed class GameplayPresenter : Presenter<IGameplayView>, IGameplayControls
    {
        private readonly IApplicationRouteNavigator _routeNavigator;
        private readonly IGameplayRouteHost _routeHost;
        private readonly GameplaySceneContext _sceneContext;
        private readonly ApplicationRoute _returnRoute;
        private readonly IInputService _input;
        private readonly IInputAction _returnAction;
        private readonly ILogService _logging;
        private readonly IUIPopupService _popupService;
        private readonly string _pausePopupRoute;
        private readonly string _inputMapId;
        private readonly AsyncInteractionGate _interactionGate =
            new AsyncInteractionGate();

        private IInputMapHandle _inputMapHandle;
        private bool _observing;
        private int _activationVersion;
        private bool _pausing;
        private bool _returning;

        public event Action StateChanged;

        public bool IsInteractable => _observing && !_pausing && !_returning;
        public bool IsPausing => _pausing;
        public bool IsReturningToMenu => _returning;

        internal GameplayPresenter(
            IGameplayView view,
            GameplaySceneContext sceneContext,
            IApplicationRouteNavigator routeNavigator,
            IGameplayRouteHost routeHost,
            IInputService input,
            IUIPopupService popupService,
            ILogService logging,
            GameplayConfig config,
            ApplicationRoute returnRoute)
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
            _popupService = popupService
                ?? throw new ArgumentNullException(nameof(popupService));
            _logging = logging
                ?.For<GameplayPresenter>()
                ?? throw new ArgumentNullException(nameof(logging));

            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            _inputMapId = config.GameplayInputMapId;
            _returnRoute = returnRoute ?? throw new ArgumentNullException(nameof(returnRoute));
            _pausePopupRoute = config.PausePopupRoute;
            _returnAction = _input
                .GetMap(_inputMapId)
                .GetAction(config.ReturnToMenuActionId);
        }

        public void RequestPause() => OnPauseRequested();

        public void RequestReturnToMenu() => OnReturnToMenuRequested();

        protected override void OnInitialize()
        {
            _routeHost.Attach(View, _sceneContext);
        }

        protected override void OnActivate()
        {
            _observing = true;
            _activationVersion++;
            _returnAction.Performed += OnReturnToMenuRequested;
            _inputMapHandle = _input.AcquireMap(_inputMapId);
            SetState(false, false);
        }

        protected override void OnDeactivate()
        {
            _observing = false;
            _activationVersion++;
            _returnAction.Performed -= OnReturnToMenuRequested;
            ReleaseInputMap();
            SetState(false, false);
        }

        protected override void OnDispose()
        {
            _observing = false;
            _activationVersion++;
            _returnAction.Performed -= OnReturnToMenuRequested;
            ReleaseInputMap();
            _routeHost.Detach(View, _sceneContext);
            _interactionGate.Dispose();
            SetState(false, false);
            StateChanged = null;
        }

        private void SetState(bool pausing, bool returning)
        {
            _pausing = pausing;
            _returning = returning;
            StateChanged?.Invoke();
        }

        private async void OnPauseRequested()
        {
            if (!_observing || !_interactionGate.TryEnter(out IDisposable lease))
            {
                return;
            }

            int version = _activationVersion;
            CancellationToken token = LifetimeToken;
            using (lease)
            {
                try
                {
                    SetState(true, false);
                    await _popupService.PresentAsync(
                        new UINavigationRequest(_routeHost.PausePopupRoute(_pausePopupRoute)),
                        UIPopupPresentationMode.Stack,
                        token);
                }
                catch (OperationCanceledException)
                    when (token.IsCancellationRequested)
                {
                }
                catch (Exception exception)
                {
                    _logging.Error(
                        "Opening the gameplay pause popup failed.",
                        exception);
                }
                finally
                {
                    if (_observing && version == _activationVersion && !IsDisposed)
                    {
                        SetState(false, false);
                    }
                }
            }
        }

        private async void OnReturnToMenuRequested()
        {
            if (!_observing || !_interactionGate.TryEnter(out IDisposable lease))
            {
                return;
            }

            int version = _activationVersion;
            CancellationToken token = LifetimeToken;
            using (lease)
            {
                try
                {
                    SetState(false, true);
                    await _routeNavigator.NavigateAsync(
                        _returnRoute,
                        token);
                }
                catch (OperationCanceledException)
                    when (token.IsCancellationRequested)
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
                    if (_observing && version == _activationVersion && !IsDisposed)
                    {
                        SetState(false, false);
                    }
                }
            }
        }

        private void ReleaseInputMap()
        {
            IInputMapHandle handle = _inputMapHandle;
            _inputMapHandle = null;
            handle?.Dispose();
        }
    }
}
