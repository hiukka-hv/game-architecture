using System;
using Cysharp.Threading.Tasks;
using Game.Persistent.ApplicationUi.InAppNotifications;
using UnityArchitect.Platforms.Unity.MVP;
using UnityArchitect.Systems.Logging;

namespace Game.Persistent.ApplicationUi.Connectivity
{
    internal sealed class ConnectivityRequirementPresenter :
        Presenter<ConnectivityRequirementView>
    {
        private readonly IApplicationConnectivityRequirement _requirement;
        private readonly ConnectivityPresentationConfig _config;
        private readonly ILogService _logging;

        public ConnectivityRequirementPresenter(
            ConnectivityRequirementView view,
            IApplicationConnectivityRequirement requirement,
            ConnectivityPresentationConfig config,
            ILogService logging)
            : base(view)
        {
            _requirement = requirement
                ?? throw new ArgumentNullException(nameof(requirement));
            _config = config
                ?? throw new ArgumentNullException(nameof(config));
            _logging = logging
                ?.For<ConnectivityRequirementPresenter>()
                ?? throw new ArgumentNullException(nameof(logging));
        }

        protected override void OnInitialize()
        {
            View.ValidateConfiguration();
            _config.Validate();
            View.Configure(
                _config.RequiredTitleKey,
                _config.RequiredMessageKey,
                _config.RetryActionKey);
            View.SetState(false, false);
        }

        protected override void OnActivate()
        {
            _requirement.Changed += Render;
            View.RetryRequested += OnRetryRequested;
            Render();
        }

        protected override void OnDeactivate()
        {
            _requirement.Changed -= Render;
            View.RetryRequested -= OnRetryRequested;
            View.SetState(false, false);
        }

        protected override void OnDispose()
        {
            _requirement.Changed -= Render;
            View.RetryRequested -= OnRetryRequested;
            View.SetState(false, false);
        }

        private void Render()
        {
            View.SetState(
                _requirement.IsVisible,
                _requirement.IsChecking);
        }

        private void OnRetryRequested()
        {
            _requirement.RetryAsync().Forget(
                OnRetryFailed);
        }

        private void OnRetryFailed(Exception exception)
        {
            if (exception is OperationCanceledException)
            {
                return;
            }

            _logging.Error(
                "Connectivity retry failed unexpectedly.",
                exception);
        }
    }
}
