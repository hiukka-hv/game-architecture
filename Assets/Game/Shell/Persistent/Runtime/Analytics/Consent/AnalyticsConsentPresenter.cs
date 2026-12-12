using System;
using Cysharp.Threading.Tasks;
using UnityArchitect.Platforms.Unity.MVP;
using UnityArchitect.Systems.Logging;

namespace Game.Persistent.Analytics.Consent
{
    internal sealed class AnalyticsConsentPresenter :
        Presenter<AnalyticsConsentView>
    {
        private readonly IAnalyticsConsentRequirement _requirement;
        private readonly AnalyticsConsentPresentationConfig _config;
        private readonly ILogService _logging;

        public AnalyticsConsentPresenter(
            AnalyticsConsentView view,
            IAnalyticsConsentRequirement requirement,
            AnalyticsConsentPresentationConfig config,
            ILogService logging)
            : base(view)
        {
            _requirement = requirement;
            _config = config;
            _logging = logging
                ?.For<AnalyticsConsentPresenter>()
                ?? throw new ArgumentNullException(nameof(logging));
        }

        protected override void OnInitialize()
        {
            View.ValidateConfiguration();

            if (_config != null)
            {
                View.Configure(_config);
            }

            View.SetState(false, false);
        }

        protected override void OnActivate()
        {
            if (_requirement != null && _config != null)
            {
                _requirement.Changed += Render;
                View.AllowRequested += OnAllowRequested;
                View.DeclineRequested += OnDeclineRequested;
            }

            Render();
        }

        protected override void OnDeactivate()
        {
            Unsubscribe();
            View.SetState(false, false);
        }

        protected override void OnDispose()
        {
            Unsubscribe();
            View.SetState(false, false);
        }

        private void Render()
        {
            bool isAvailable = _requirement != null && _config != null;
            View.SetState(
                isAvailable && _requirement.IsVisible,
                isAvailable && _requirement.IsSubmitting);
        }

        private void OnAllowRequested()
        {
            _requirement.GrantAsync().Forget(OnSubmissionFailed);
        }

        private void OnDeclineRequested()
        {
            _requirement.DenyAsync().Forget(OnSubmissionFailed);
        }

        private void OnSubmissionFailed(Exception exception)
        {
            if (exception is OperationCanceledException)
            {
                return;
            }

            _logging.Error(
                "Analytics consent submission failed unexpectedly.",
                exception);
        }

        private void Unsubscribe()
        {
            if (_requirement == null || _config == null)
            {
                return;
            }

            _requirement.Changed -= Render;
            View.AllowRequested -= OnAllowRequested;
            View.DeclineRequested -= OnDeclineRequested;
        }
    }
}
