using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.Advertising;
using UnityArchitect.Systems.Logging;

namespace Game.Persistent
{
    internal sealed class AdvertisingFailureLog : ISceneServiceLifetime
    {
        internal const double RepeatIntervalSeconds = 60d;

        private readonly IAdvertisingService _advertising;
        private readonly ILogService _logging;
        private readonly Func<double> _now;
        private readonly Dictionary<string, double> _loggedAt = new Dictionary<string, double>(StringComparer.Ordinal);
        private bool _isListening;

        public AdvertisingFailureLog(IAdvertisingService advertising, ILogService logging, Func<double> now = null)
        {
            _advertising = advertising ?? throw new ArgumentNullException(nameof(advertising));
            _logging = logging?.For<AdvertisingFailureLog>() ?? throw new ArgumentNullException(nameof(logging));
            _now = now ?? (() => Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency);
        }

        public UniTask InitializeAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!_isListening)
            {
                _isListening = true;
                _advertising.FailureReported += OnFailure;
            }

            return UniTask.CompletedTask;
        }

        public UniTask ShutdownAsync(CancellationToken cancellationToken = default)
        {
            _isListening = false;
            _advertising.FailureReported -= OnFailure;
            return UniTask.CompletedTask;
        }

        private void OnFailure(AdvertisingFailure failure)
        {
            string key = $"{failure.PlacementId}|{failure.ProviderKey}|{failure.Stage}|{failure.ProviderErrorCode}";
            double now = _now();
            if (_loggedAt.TryGetValue(key, out double loggedAt) && now - loggedAt < RepeatIntervalSeconds)
            {
                return;
            }

            _loggedAt[key] = now;
            _logging.Warning(Describe(failure));
        }

        private static string Describe(AdvertisingFailure failure)
        {
            string subject = failure.PlacementId.Length > 0 ? $"'{failure.PlacementId}'" : "advertising";
            string code = failure.ProviderErrorCode.Length > 0 ? $" (code {failure.ProviderErrorCode})" : string.Empty;
            string retry = failure.WillRetry
                ? $" Retry {failure.RetryAttempt} in {failure.RetryDelaySeconds:0.#} s."
                : string.Empty;
            return $"{failure.Stage} failed for {subject} on {failure.ProviderKey}{code}: {failure.Message}{retry}";
        }
    }
}
