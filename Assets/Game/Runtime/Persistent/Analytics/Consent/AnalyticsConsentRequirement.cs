using System;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.Privacy;

namespace Game.Persistent.Analytics.Consent
{
    internal sealed class AnalyticsConsentRequirement :
        IAnalyticsConsentRequirement,
        ISceneServiceLifetime
    {
        private readonly string _purposeId;
        private readonly IPrivacyConsentService _privacy;
        private readonly IPrivacyConsentDecisionService _decisions;

        private TaskCompletionSource<bool> _completion;
        private CancellationTokenRegistration _cancellationRegistration;
        private bool _initialized;
        private bool _isSubmitting;

        public bool IsEnabled => _privacy != null && _decisions != null;
        public bool IsVisible => _completion != null;
        public bool IsSubmitting => _isSubmitting;

        public event Action Changed;

        public AnalyticsConsentRequirement(
            string purposeId = null,
            IPrivacyConsentService privacy = null,
            IPrivacyConsentDecisionService decisions = null)
        {
            bool hasPurpose = !string.IsNullOrWhiteSpace(purposeId);
            bool hasPrivacy = privacy != null;
            bool hasDecisions = decisions != null;

            if (hasPurpose != hasPrivacy || hasPurpose != hasDecisions)
            {
                throw new ArgumentException(
                    "Analytics consent requires purpose, Privacy state, and " +
                    "decision service together, or none of them.");
            }

            _purposeId = hasPurpose
                ? PrivacyPurposeId.Require(purposeId)
                : string.Empty;
            _privacy = privacy;
            _decisions = decisions;
        }

        public UniTask InitializeAsync(
            CancellationToken cancellationToken = default)
        {
            if (_initialized)
            {
                return UniTask.CompletedTask;
            }

            cancellationToken.ThrowIfCancellationRequested();

            if (IsEnabled)
            {
                _privacy.Changed += OnPrivacyChanged;
            }

            _initialized = true;
            return UniTask.CompletedTask;
        }

        public UniTask ShutdownAsync(
            CancellationToken cancellationToken = default)
        {
            if (!_initialized)
            {
                return UniTask.CompletedTask;
            }

            if (IsEnabled)
            {
                _privacy.Changed -= OnPrivacyChanged;
            }

            CancelActiveRequirement();
            _initialized = false;
            Changed = null;
            return UniTask.CompletedTask;
        }

        public async UniTask EnsureDecisionAsync(
            CancellationToken cancellationToken = default)
        {
            if (!_initialized)
            {
                throw new InvalidOperationException(
                    "Analytics consent requirement is not initialized.");
            }

            if (!IsEnabled || HasResolvedDecision(_privacy.Current))
            {
                return;
            }

            cancellationToken.ThrowIfCancellationRequested();

            if (_completion != null)
            {
                throw new InvalidOperationException(
                    "Only one Analytics consent requirement may be active.");
            }

            _completion = new TaskCompletionSource<bool>(
                TaskCreationOptions.RunContinuationsAsynchronously);
            Task completionTask = _completion.Task;
            _cancellationRegistration = cancellationToken.Register(
                CancelFromCaller);
            Changed?.Invoke();

            CompleteIfResolved(_privacy.Current);
            await completionTask.AsUniTask();
        }

        public UniTask GrantAsync()
        {
            return SubmitAsync(PrivacyConsentStatus.Granted);
        }

        public UniTask DenyAsync()
        {
            return SubmitAsync(PrivacyConsentStatus.Denied);
        }

        private async UniTask SubmitAsync(PrivacyConsentStatus status)
        {
            if (_completion == null || _isSubmitting)
            {
                return;
            }

            _isSubmitting = true;
            Changed?.Invoke();

            try
            {
                await _decisions.SetConsentAsync(
                        _purposeId,
                        status)
                    .AsUniTask();
                CompleteIfResolved(_privacy.Current);
            }
            finally
            {
                if (_completion != null)
                {
                    _isSubmitting = false;
                    Changed?.Invoke();
                }
            }
        }

        private void OnPrivacyChanged(PrivacyConsentServiceSnapshot snapshot)
        {
            CompleteIfResolved(snapshot);
        }

        private void CompleteIfResolved(
            PrivacyConsentServiceSnapshot snapshot)
        {
            if (_completion == null || !HasResolvedDecision(snapshot))
            {
                return;
            }

            TaskCompletionSource<bool> completion = _completion;
            ClearActiveRequirement();
            completion.TrySetResult(true);
        }

        private bool HasResolvedDecision(
            PrivacyConsentServiceSnapshot snapshot)
        {
            if (snapshot == null ||
                !snapshot.TryGet(
                    _purposeId,
                    out PrivacyConsentRecord record))
            {
                return false;
            }

            return record.Status == PrivacyConsentStatus.Granted ||
                   record.Status == PrivacyConsentStatus.Denied ||
                   record.Status == PrivacyConsentStatus.NotRequired;
        }

        private void CancelActiveRequirement()
        {
            TaskCompletionSource<bool> completion = _completion;
            ClearActiveRequirement();
            completion?.TrySetCanceled();
        }

        private void CancelFromCaller()
        {
            TaskCompletionSource<bool> completion = _completion;
            ClearActiveRequirement(false);
            completion?.TrySetCanceled();
        }

        private void ClearActiveRequirement(
            bool disposeCancellationRegistration = true)
        {
            if (_completion == null)
            {
                return;
            }

            _completion = null;
            _isSubmitting = false;

            if (disposeCancellationRegistration)
            {
                _cancellationRegistration.Dispose();
            }

            _cancellationRegistration = default;
            Changed?.Invoke();
        }
    }
}
