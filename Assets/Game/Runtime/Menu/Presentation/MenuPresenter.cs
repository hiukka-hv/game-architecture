using System;
using System.Threading;
using Game.ApplicationRouting;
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
        private readonly IApplicationRouteNavigator _routeNavigator;
        private readonly ApplicationRoute _startRoute;
        private readonly IInputService _input;
        private readonly IInputAction _startAction;
        private readonly IInputAction _backAction;
        private readonly Action _moveToBackground;
        private readonly ILogService _logging;
        private readonly UINavigationRequest _settingsRequest;
        private readonly UINavigationRequest _shopRequest;
        private readonly string _inputMapId;
        private readonly AsyncInteractionGate _interactionGate =
            new AsyncInteractionGate();
        private readonly CancellationTokenSource _lifetimeSource =
            new CancellationTokenSource();

        private IInputMapHandle _inputMapHandle;

        public MenuPresenter(
            IMenuView view,
            IUIPopupService popupService,
            IApplicationRouteNavigator routeNavigator,
            IInputService input,
            ILogService logging,
            ApplicationRoute startRoute,
            string inputMapId,
            string startActionId,
            string settingsPopupRoute,
            string shopPopupRoute,
            string backActionId = null,
            Action moveToBackground = null)
            : base(view)
        {
            _moveToBackground = moveToBackground ?? AndroidTaskBackground.Move;
            _popupService = popupService
                ?? throw new ArgumentNullException(nameof(popupService));
            _routeNavigator = routeNavigator
                ?? throw new ArgumentNullException(nameof(routeNavigator));
            _startRoute = startRoute
                ?? throw new ArgumentNullException(nameof(startRoute));
            _input = input
                ?? throw new ArgumentNullException(nameof(input));
            _logging = logging
                ?.For<MenuPresenter>()
                ?? throw new ArgumentNullException(nameof(logging));
            _settingsRequest =
                new UINavigationRequest(settingsPopupRoute);
            _shopRequest = new UINavigationRequest(shopPopupRoute);

            _startRoute.Validate();
            ValidateValue(inputMapId, nameof(inputMapId));
            ValidateValue(startActionId, nameof(startActionId));
            _inputMapId = inputMapId;
            _startAction = _input
                .GetMap(_inputMapId)
                .GetAction(startActionId);
            _backAction = string.IsNullOrWhiteSpace(backActionId)
                ? null
                : _input.GetMap(_inputMapId).GetAction(backActionId);
        }

        protected override void OnInitialize()
        {
            View.SetStartBusy(false);
            View.SetStartInteractable(true);
            View.SetSettingsBusy(false);
            View.SetSettingsInteractable(true);
            View.SetShopBusy(false);
            View.SetShopInteractable(true);
        }

        protected override void OnActivate()
        {
            View.StartRequested += OnStartRequested;
            View.SettingsRequested += OnSettingsRequested;
            View.ShopRequested += OnShopRequested;
            _startAction.Performed += OnStartRequested;
            if (_backAction != null)
            {
                _backAction.Performed += OnBackRequested;
            }

            _inputMapHandle = _input.AcquireMap(_inputMapId);
        }

        protected override void OnDeactivate()
        {
            View.StartRequested -= OnStartRequested;
            View.SettingsRequested -= OnSettingsRequested;
            View.ShopRequested -= OnShopRequested;
            _startAction.Performed -= OnStartRequested;
            if (_backAction != null)
            {
                _backAction.Performed -= OnBackRequested;
            }

            ReleaseInputMap();
            View.SetStartBusy(false);
        }

        protected override void OnDispose()
        {
            View.StartRequested -= OnStartRequested;
            View.SettingsRequested -= OnSettingsRequested;
            View.ShopRequested -= OnShopRequested;
            _startAction.Performed -= OnStartRequested;
            if (_backAction != null)
            {
                _backAction.Performed -= OnBackRequested;
            }

            ReleaseInputMap();
            _lifetimeSource.Cancel();
            _lifetimeSource.Dispose();
            _interactionGate.Dispose();
            View.SetStartBusy(false);
            View.SetSettingsBusy(false);
            View.SetShopBusy(false);
        }

        // System back (Android back, Escape, gamepad East): close the top popup
        // first; on the root Menu screen leave the app as Android expects.
        private async void OnBackRequested()
        {
            if (_popupService.IsNavigating ||
                !_interactionGate.TryEnter(out IDisposable lease))
            {
                return;
            }

            using (lease)
            {
                try
                {
                    if (_popupService.Depth > 0)
                    {
                        await _popupService.DismissAsync(_lifetimeSource.Token);
                        return;
                    }

                    _moveToBackground();
                }
                catch (OperationCanceledException)
                    when (_lifetimeSource.IsCancellationRequested)
                {
                }
                catch (Exception exception)
                {
                    _logging.Warning("Back navigation failed.", exception);
                }
            }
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
                    await _routeNavigator.NavigateAsync(
                        _startRoute,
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

        private async void OnShopRequested()
        {
            if (!_interactionGate.TryEnter(out IDisposable lease))
            {
                return;
            }

            using (lease)
            {
                try
                {
                    View.SetShopBusy(true);
                    await _popupService.PresentAsync(
                        _shopRequest,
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
                        "Opening the Shop popup failed.",
                        exception);
                }
                finally
                {
                    if (!IsDisposed)
                    {
                        View.SetShopBusy(false);
                    }
                }
            }
        }

        private void ReleaseInputMap()
        {
            _inputMapHandle?.Dispose();
            _inputMapHandle = null;
        }

        private static void ValidateValue(
            string value,
            string parameterName)
        {
            if (string.IsNullOrWhiteSpace(value) ||
                !string.Equals(
                    value,
                    value.Trim(),
                    StringComparison.Ordinal))
            {
                throw new ArgumentException(
                    "Value must contain trimmed text.",
                    parameterName);
            }
        }
    }
}
