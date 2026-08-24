using System;
using System.Threading;
using Game.Gameplay;
using UnityArchitect.Platforms.Unity.MVP;
using UnityArchitect.Systems.Input;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Presentation;
using UnityArchitect.Systems.UINavigation;

namespace Game.Menu
{
    public sealed class MenuPresenter : Presenter<IMenuView>
    {
        private readonly IUIPopupService _popupService;
        private readonly IGameplayFlow _gameplayFlow;
        private readonly IInputService _input;
        private readonly IInputAction _startAction;
        private readonly ILogService _logging;
        private readonly UINavigationRequest _settingsRequest;
        private readonly string _inputMapId;
        private readonly AsyncInteractionGate _interactionGate =
            new AsyncInteractionGate();
        private readonly CancellationTokenSource _lifetimeSource =
            new CancellationTokenSource();

        private IInputMapHandle _inputMapHandle;

        public MenuPresenter(
            IMenuView view,
            IUIPopupService popupService,
            IGameplayFlow gameplayFlow,
            IInputService input,
            ILogService logging,
            GameplayConfig gameplayConfig,
            string settingsPopupRoute)
            : base(view)
        {
            _popupService = popupService
                ?? throw new ArgumentNullException(nameof(popupService));
            _gameplayFlow = gameplayFlow
                ?? throw new ArgumentNullException(nameof(gameplayFlow));
            _input = input
                ?? throw new ArgumentNullException(nameof(input));
            _logging = logging
                ?.For<MenuPresenter>()
                ?? throw new ArgumentNullException(nameof(logging));
            _settingsRequest =
                new UINavigationRequest(settingsPopupRoute);

            if (gameplayConfig == null)
            {
                throw new ArgumentNullException(nameof(gameplayConfig));
            }

            _inputMapId = gameplayConfig.MenuInputMapId;
            _startAction = _input
                .GetMap(_inputMapId)
                .GetAction(gameplayConfig.StartActionId);
        }

        protected override void OnInitialize()
        {
            View.SetStartBusy(false);
            View.SetStartInteractable(true);
            View.SetSettingsBusy(false);
            View.SetSettingsInteractable(true);
        }

        protected override void OnActivate()
        {
            View.StartRequested += OnStartRequested;
            View.SettingsRequested += OnSettingsRequested;
            _startAction.Performed += OnStartRequested;
            _inputMapHandle = _input.AcquireMap(_inputMapId);
        }

        protected override void OnDeactivate()
        {
            View.StartRequested -= OnStartRequested;
            View.SettingsRequested -= OnSettingsRequested;
            _startAction.Performed -= OnStartRequested;
            ReleaseInputMap();
            View.SetStartBusy(false);
        }

        protected override void OnDispose()
        {
            View.StartRequested -= OnStartRequested;
            View.SettingsRequested -= OnSettingsRequested;
            _startAction.Performed -= OnStartRequested;
            ReleaseInputMap();
            _lifetimeSource.Cancel();
            _lifetimeSource.Dispose();
            _interactionGate.Dispose();
            View.SetStartBusy(false);
            View.SetSettingsBusy(false);
        }

        private async void OnStartRequested()
        {
            if (!_interactionGate.TryEnter(out IDisposable lease))
            {
                return;
            }

            using (lease)
            {
                try
                {
                    View.SetStartBusy(true);
                    await _gameplayFlow.StartGameplayAsync(
                        _lifetimeSource.Token);
                }
                catch (OperationCanceledException)
                    when (_lifetimeSource.IsCancellationRequested)
                {
                }
                catch (Exception exception)
                {
                    _logging.Error(
                        "Starting gameplay failed.",
                        exception);
                }
                finally
                {
                    if (!IsDisposed)
                    {
                        View.SetStartBusy(false);
                    }
                }
            }
        }

        private async void OnSettingsRequested()
        {
            if (!_interactionGate.TryEnter(out IDisposable lease))
            {
                return;
            }

            using (lease)
            {
                try
                {
                    View.SetSettingsBusy(true);
                    await _popupService.PresentAsync(
                        _settingsRequest,
                        UIPopupPresentationMode.Enqueue,
                        _lifetimeSource.Token);
                }
                catch (OperationCanceledException)
                    when (_lifetimeSource.IsCancellationRequested)
                {
                }
                catch (Exception exception)
                {
                    _logging.Error(
                        "Opening the Settings popup failed.",
                        exception);
                }
                finally
                {
                    if (!IsDisposed)
                    {
                        View.SetSettingsBusy(false);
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
