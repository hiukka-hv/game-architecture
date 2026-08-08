using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityArchitect.Systems.Privacy;

namespace UnityArchitect.Platforms.Unity.Privacy.AppOwned
{
    internal sealed class AppOwnedPrivacyConsentProvider :
        IPrivacyConsentProvider,
        IPrivacyConsentDecisionProvider
    {
        private readonly object _sync = new object();
        private readonly string _purposeId;
        private readonly int _policyVersion;
        private readonly string _statusKey;
        private readonly string _versionKey;
        private readonly string _updatedAtKey;

        private PrivacyConsentProviderSnapshot _current =
            PrivacyConsentProviderSnapshot.Uninitialized();
        private bool _disposed;

        public event Action<PrivacyConsentProviderSnapshot> Changed;

        public PrivacyConsentProviderSnapshot Current
        {
            get
            {
                lock (_sync)
                {
                    return _current;
                }
            }
        }

        public AppOwnedPrivacyConsentProvider(
            string purposeId,
            int policyVersion,
            string storageKeyPrefix)
        {
            _purposeId = PrivacyPurposeId.Require(purposeId);

            if (policyVersion <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(policyVersion));
            }

            if (string.IsNullOrWhiteSpace(storageKeyPrefix))
            {
                throw new ArgumentException(
                    "Privacy storage key prefix cannot be empty.",
                    nameof(storageKeyPrefix));
            }

            _policyVersion = policyVersion;
            string key = storageKeyPrefix.Trim() + "." + _purposeId;
            _statusKey = key + ".status";
            _versionKey = key + ".version";
            _updatedAtKey = key + ".updated_at_utc";
        }

        public async Task InitializeAsync(
            IReadOnlyList<PrivacyConsentDefinition> purposes,
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            ValidatePurposes(purposes);
            await UniTask.SwitchToMainThread(cancellationToken);
            Publish(ReadSnapshot());
        }

        public async Task RefreshAsync(
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            await UniTask.SwitchToMainThread(cancellationToken);
            Publish(ReadSnapshot());
        }

        public Task RequestConsentAsync(
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            cancellationToken.ThrowIfCancellationRequested();
            return Task.CompletedTask;
        }

        public Task ShowPrivacyOptionsAsync(
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            cancellationToken.ThrowIfCancellationRequested();
            return Task.CompletedTask;
        }

        public async Task SetConsentAsync(
            string purposeId,
            PrivacyConsentStatus status,
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            string normalized = PrivacyPurposeId.Require(purposeId);

            if (!string.Equals(
                    normalized,
                    _purposeId,
                    StringComparison.Ordinal))
            {
                throw new ArgumentException(
                    $"App-owned Privacy provider does not own purpose " +
                    $"'{normalized}'.",
                    nameof(purposeId));
            }

            if (status != PrivacyConsentStatus.Granted &&
                status != PrivacyConsentStatus.Denied)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(status),
                    "App-owned consent must be Granted or Denied.");
            }

            await UniTask.SwitchToMainThread(cancellationToken);
            long updatedAtUnixSeconds =
                DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            DateTimeOffset updatedAtUtc =
                DateTimeOffset.FromUnixTimeSeconds(updatedAtUnixSeconds);
            PlayerPrefs.SetInt(_statusKey, (int)status);
            PlayerPrefs.SetInt(_versionKey, _policyVersion);
            PlayerPrefs.SetString(
                _updatedAtKey,
                updatedAtUnixSeconds.ToString(
                    CultureInfo.InvariantCulture));
            PlayerPrefs.Save();
            Publish(CreateSnapshot(status, updatedAtUtc));
        }

        public void Dispose()
        {
            lock (_sync)
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
                _current = PrivacyConsentProviderSnapshot.Uninitialized();
            }
        }

        private PrivacyConsentProviderSnapshot ReadSnapshot()
        {
            int storedVersion = PlayerPrefs.GetInt(_versionKey, 0);
            int rawStatus = PlayerPrefs.GetInt(
                _statusKey,
                (int)PrivacyConsentStatus.Unknown);
            bool hasUpdatedAt = TryReadUpdatedAt(
                out DateTimeOffset updatedAtUtc);
            PrivacyConsentStatus status =
                storedVersion == _policyVersion &&
                (rawStatus == (int)PrivacyConsentStatus.Granted ||
                 rawStatus == (int)PrivacyConsentStatus.Denied) &&
                hasUpdatedAt
                    ? (PrivacyConsentStatus)rawStatus
                    : PrivacyConsentStatus.Unknown;
            return CreateSnapshot(
                status,
                updatedAtUtc);
        }

        private PrivacyConsentProviderSnapshot CreateSnapshot(
            PrivacyConsentStatus status,
            DateTimeOffset updatedAtUtc)
        {
            bool unknown = status == PrivacyConsentStatus.Unknown;
            return new PrivacyConsentProviderSnapshot(
                isInitialized: true,
                isDegraded: unknown,
                records: new[]
                {
                    new PrivacyConsentRecord(
                        _purposeId,
                        status,
                        updatedAtUtc)
                },
                lastError: unknown
                    ? $"App-owned consent for '{_purposeId}' has not been " +
                      "recorded for policy version " + _policyVersion + "."
                    : string.Empty);
        }

        private bool TryReadUpdatedAt(
            out DateTimeOffset updatedAtUtc)
        {
            updatedAtUtc = DateTimeOffset.UnixEpoch;
            string raw = PlayerPrefs.GetString(_updatedAtKey, string.Empty);

            if (!long.TryParse(
                    raw,
                    NumberStyles.Integer,
                    CultureInfo.InvariantCulture,
                    out long unixSeconds))
            {
                return false;
            }

            try
            {
                updatedAtUtc = DateTimeOffset.FromUnixTimeSeconds(
                    unixSeconds);
                return true;
            }
            catch (ArgumentOutOfRangeException)
            {
                return false;
            }
        }

        private void ValidatePurposes(
            IReadOnlyList<PrivacyConsentDefinition> purposes)
        {
            if (purposes == null || purposes.Count != 1 ||
                purposes[0] == null ||
                !string.Equals(
                    purposes[0].Id,
                    _purposeId,
                    StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    $"App-owned Privacy provider requires exactly purpose " +
                    $"'{_purposeId}'.");
            }
        }

        private void Publish(PrivacyConsentProviderSnapshot snapshot)
        {
            Action<PrivacyConsentProviderSnapshot> handlers;

            lock (_sync)
            {
                if (_disposed)
                {
                    return;
                }

                _current = snapshot;
                handlers = Changed;
            }

            if (handlers == null)
            {
                return;
            }

            Delegate[] invocationList = handlers.GetInvocationList();

            for (int index = 0; index < invocationList.Length; index++)
            {
                try
                {
                    ((Action<PrivacyConsentProviderSnapshot>)
                        invocationList[index]).Invoke(snapshot);
                }
                catch
                {
                    // Observers must not corrupt consent persistence.
                }
            }
        }

        private void ThrowIfDisposed()
        {
            lock (_sync)
            {
                if (_disposed)
                {
                    throw new ObjectDisposedException(
                        nameof(AppOwnedPrivacyConsentProvider));
                }
            }
        }
    }
}
