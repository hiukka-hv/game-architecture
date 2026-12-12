using System;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using UnityArchitect.Platforms.Unity.Events;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.Analytics;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Privacy;

namespace Game.Persistent
{
    internal sealed class AnalyticsCollectionPolicyCoordinator :
        ISceneServiceLifetime
    {
        private readonly bool _localCollectionEnabled;
        private readonly BoolVariable _operationalCollectionEnabled;
        private readonly IPrivacyConsentService _privacy;
        private readonly string _privacyPurposeId;
        private readonly IAnalyticsService _analytics;
        private readonly ILogService _logging;

        private IScriptableSubscription _operationalSubscription;
        private CancellationTokenSource _lifetimeSource;
        private bool _initialized;

        public AnalyticsCollectionPolicyCoordinator(
            bool localCollectionEnabled,
            BoolVariable operationalCollectionEnabled,
            IPrivacyConsentService privacy,
            string privacyPurposeId,
            IAnalyticsService analytics,
            ILogService logging)
        {
            if ((privacy == null) !=
                string.IsNullOrWhiteSpace(privacyPurposeId))
            {
                throw new ArgumentException(
                    "Privacy service and purpose must be configured together.");
            }

            _localCollectionEnabled = localCollectionEnabled;
            _operationalCollectionEnabled =
                operationalCollectionEnabled;
            _privacy = privacy;
            _privacyPurposeId = privacyPurposeId?.Trim() ?? string.Empty;
            _analytics = analytics ??
                throw new ArgumentNullException(nameof(analytics));
            _logging = (logging ??
                throw new ArgumentNullException(nameof(logging)))
                .For<AnalyticsCollectionPolicyCoordinator>();
        }

        public async UniTask InitializeAsync(
            CancellationToken cancellationToken = default)
        {
            if (_initialized)
            {
                return;
            }

            cancellationToken.ThrowIfCancellationRequested();
            _lifetimeSource = new CancellationTokenSource();

            if (_operationalCollectionEnabled != null)
            {
                _operationalSubscription = _operationalCollectionEnabled
                    .SubscribeChanged(
                        OnOperationalCollectionChanged,
                        owner: _operationalCollectionEnabled,
                        description:
                            "Analytics operational collection policy");
            }

            if (_privacy != null)
            {
                _privacy.Changed += OnPrivacyChanged;
            }

            _initialized = true;

            try
            {
                await ApplyAsync(cancellationToken);
            }
            catch
            {
                await ShutdownAsync(CancellationToken.None);
                throw;
            }
        }

        public UniTask ShutdownAsync(
            CancellationToken cancellationToken = default)
        {
            if (!_initialized)
            {
                return UniTask.CompletedTask;
            }

            if (_privacy != null)
            {
                _privacy.Changed -= OnPrivacyChanged;
            }

            _operationalSubscription?.Dispose();
            _operationalSubscription = null;
            _lifetimeSource?.Cancel();
            _lifetimeSource?.Dispose();
            _lifetimeSource = null;
            _initialized = false;
            return UniTask.CompletedTask;
        }

        internal Task ApplyAsync(
            CancellationToken cancellationToken = default)
        {
            bool operationalAllowed =
                _operationalCollectionEnabled == null ||
                _operationalCollectionEnabled.Value;
            bool privacyAllowed = _privacy == null ||
                _privacy.CanCollect(_privacyPurposeId);

            return _analytics.SetCollectionEnabledAsync(
                _localCollectionEnabled &&
                operationalAllowed &&
                privacyAllowed,
                cancellationToken);
        }

        private void OnOperationalCollectionChanged(bool isEnabled)
        {
            ObserveApply();
        }

        private void OnPrivacyChanged(
            PrivacyConsentServiceSnapshot snapshot)
        {
            ObserveApply();
        }

        private void ObserveApply()
        {
            Task operation;

            try
            {
                operation = ApplyAsync(
                    _lifetimeSource?.Token ?? CancellationToken.None);
            }
            catch (Exception exception)
            {
                _logging.Warning(
                    "Applying the Analytics collection policy failed.",
                    exception);
                return;
            }

            _ = operation.ContinueWith(
                task =>
                {
                    Exception exception = task.Exception?.GetBaseException();
                    if (exception != null)
                    {
                        _logging.Warning(
                            "Applying the Analytics collection policy " +
                            "failed.",
                            exception);
                    }
                },
                CancellationToken.None,
                TaskContinuationOptions.ExecuteSynchronously |
                TaskContinuationOptions.OnlyOnFaulted,
                TaskScheduler.Default);
        }
    }
}
