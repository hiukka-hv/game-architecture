using System;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Platforms.Unity.MVP;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Presentation;
using UnityArchitect.Systems.UINavigation;

namespace Game.Menu
{
    public sealed class MenuPresenter : Presenter<IMenuView>
    {
        private readonly IUIPopupService _popupService;
        private readonly ILogService _logging;
        private readonly UINavigationRequest _settingsRequest;
        private readonly AsyncInteractionGate _interactionGate =
            new AsyncInteractionGate();
        private readonly CancellationTokenSource _lifetimeSource =
            new CancellationTokenSource();

        public MenuPresenter(
            IMenuView view,
            IUIPopupService popupService,
            ILogService logging,
            string settingsPopupRoute)
            : base(view)
        {
            _popupService = popupService
                ?? throw new ArgumentNullException(nameof(popupService));
            _logging = logging
                ?.For<MenuPresenter>()
                ?? throw new ArgumentNullException(nameof(logging));
            _settingsRequest =
                new UINavigationRequest(settingsPopupRoute);
        }

        protected override void OnInitialize()
        {
            View.SetSettingsBusy(false);
            View.SetSettingsInteractable(true);
        }

        protected override void OnActivate()
        {
            View.SettingsRequested += OnSettingsRequested;
        }

        protected override void OnDeactivate()
        {
            View.SettingsRequested -= OnSettingsRequested;
        }

        protected override void OnDispose()
        {
            View.SettingsRequested -= OnSettingsRequested;
            _lifetimeSource.Cancel();
            _lifetimeSource.Dispose();
            _interactionGate.Dispose();
            View.SetSettingsBusy(false);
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
    }
}
