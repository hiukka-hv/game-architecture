using System;
using System.Threading;
using Game.ApplicationRouting;
using UnityArchitect.Platforms.Unity.MVP;
using UnityArchitect.Systems.Input;
using UnityArchitect.Systems.Localization;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Presentation;
using UnityArchitect.Systems.UINavigation;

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
        private readonly IUIPopupService _popupService;
        private readonly ILocalizationService _localization;
        private readonly MissionSessionFactory _missionSessions;
        private readonly MissionSnapshotEventChannel _snapshots;
        private readonly MissionNotificationCoordinator _notifications;
        private readonly MissionConfig _missionConfig;
        private readonly string _pausePopupRoute;
        private readonly string _inputMapId;
        private readonly AsyncInteractionGate _interactionGate =
            new AsyncInteractionGate();
        private readonly CancellationTokenSource _lifetimeSource =
            new CancellationTokenSource();

        private IInputMapHandle _inputMapHandle;
        private IDisposable _snapshotSubscription;
        private MissionSnapshot _latestSnapshot;
        private bool _hasSnapshot;
        private bool _observing;
        private int _activationVersion;

        internal GameplayPresenter(
            IGameplayView view,
            GameplaySceneContext sceneContext,
            IApplicationRouteNavigator routeNavigator,
            IGameplayRouteHost routeHost,
            IInputService input,
            IUIPopupService popupService,
            ILocalizationService localization,
            MissionSessionFactory missionSessions,
            MissionNotificationCoordinator notifications,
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
            _popupService = popupService
                ?? throw new ArgumentNullException(nameof(popupService));
            _localization = localization
                ?? throw new ArgumentNullException(nameof(localization));
            _missionSessions = missionSessions
                ?? throw new ArgumentNullException(nameof(missionSessions));
            _notifications = notifications
                ?? throw new ArgumentNullException(nameof(notifications));
            _logging = logging
                ?.For<GameplayPresenter>()
                ?? throw new ArgumentNullException(nameof(logging));

            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            _inputMapId = config.GameplayInputMapId;
            _returnRoute = config.ReturnRoute;
            _pausePopupRoute = config.PausePopupRoute;
            _missionConfig = config.MissionConfig;
            _snapshots = config.MissionSnapshotChannel;
            _returnAction = _input
                .GetMap(_inputMapId)
                .GetAction(config.ReturnToMenuActionId);
        }

        protected override void OnInitialize()
        {
            View.SetReturnToMenuBusy(false);
            View.SetReturnToMenuInteractable(true);
            View.SetPauseBusy(false);
            View.SetPauseInteractable(true);
            Render(
                new MissionSnapshot(
                    0,
                    _missionConfig.TargetEnergy,
                    _missionConfig.DurationSeconds,
                    false,
                    false,
                    false));
            _routeHost.Attach(View, _sceneContext);
        }

        protected override void OnActivate()
        {
            _observing = true;
            _activationVersion++;
            View.ReturnToMenuRequested += OnReturnToMenuRequested;
            View.PauseRequested += OnPauseRequested;
            _returnAction.Performed += OnReturnToMenuRequested;
            _localization.LocaleChanged += OnLocaleChanged;
            _snapshotSubscription = _snapshots.Subscribe(OnSnapshot);
            _notifications.Activate();
            _inputMapHandle = _input.AcquireMap(_inputMapId);

            if (_missionSessions.TryGetSnapshot(out MissionSnapshot snapshot))
            {
                OnSnapshot(snapshot);
                if (snapshot.IsCompleted)
                {
                    _notifications.ObserveSnapshot(snapshot);
                }
            }
        }

        protected override void OnDeactivate()
        {
            _observing = false;
            _activationVersion++;
            View.ReturnToMenuRequested -= OnReturnToMenuRequested;
            View.PauseRequested -= OnPauseRequested;
            _returnAction.Performed -= OnReturnToMenuRequested;
            _localization.LocaleChanged -= OnLocaleChanged;
            _snapshotSubscription?.Dispose();
            _snapshotSubscription = null;
            try
            {
                _notifications.Deactivate();
            }
            finally
            {
                ReleaseInputMap();
            }
            View.SetReturnToMenuBusy(false);
            View.SetPauseBusy(false);
        }

        protected override void OnDispose()
        {
            _observing = false;
            _activationVersion++;
            View.ReturnToMenuRequested -= OnReturnToMenuRequested;
            View.PauseRequested -= OnPauseRequested;
            _returnAction.Performed -= OnReturnToMenuRequested;
            _localization.LocaleChanged -= OnLocaleChanged;
            _snapshotSubscription?.Dispose();
            _snapshotSubscription = null;
            _notifications.Dispose();
            ReleaseInputMap();
            _routeHost.Detach(View, _sceneContext);
            _lifetimeSource.Cancel();
            _lifetimeSource.Dispose();
            _interactionGate.Dispose();
            View.SetReturnToMenuBusy(false);
            View.SetPauseBusy(false);
        }

        private async void OnPauseRequested()
        {
            if (!_observing || !_interactionGate.TryEnter(out IDisposable lease))
            {
                return;
            }

            int version = _activationVersion;
            CancellationToken token = _lifetimeSource.Token;
            using (lease)
            {
                try
                {
                    View.SetPauseBusy(true);
                    await _popupService.PresentAsync(
                        new UINavigationRequest(_pausePopupRoute),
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
                        View.SetPauseBusy(false);
                    }
                }
            }
        }

        private void OnSnapshot(MissionSnapshot snapshot)
        {
            if (!_observing)
            {
                return;
            }
            _latestSnapshot = snapshot;
            _hasSnapshot = true;
            Render(snapshot);
        }

        private void OnLocaleChanged(string locale)
        {
            if (_observing && _hasSnapshot)
            {
                Render(_latestSnapshot);
            }
        }

        private void Render(MissionSnapshot snapshot)
        {
            View.SetTimerText(
                _localization.Format(
                    "ui.gameplay.timer",
                    (int)Math.Ceiling(snapshot.RemainingSeconds)));
            View.SetObjectiveText(
                _localization.Format(
                    "ui.gameplay.objective",
                    snapshot.CollectedEnergy,
                    snapshot.TargetEnergy));
        }

        private async void OnReturnToMenuRequested()
        {
            if (!_observing || !_interactionGate.TryEnter(out IDisposable lease))
            {
                return;
            }

            int version = _activationVersion;
            CancellationToken token = _lifetimeSource.Token;
            using (lease)
            {
                try
                {
                    View.SetReturnToMenuBusy(true);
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
                        View.SetReturnToMenuBusy(false);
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
