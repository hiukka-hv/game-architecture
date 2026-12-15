using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.Analytics;

namespace UnityArchitect.Platforms.Unity.Adjust
{
    /// <summary>
    /// Writes the install's attribution as user properties, so every later event of every analytics backend can be
    /// filtered by its source: <c>attribution_id</c> (the Adjust id) and <c>ua_network</c>, <c>ua_campaign</c>,
    /// <c>ua_adgroup</c>, <c>ua_creative</c>. A field Adjust leaves empty is written as <c>unavailable</c>; nothing is
    /// written before Adjust reports an attribution. Subscribes while its scope lives.
    /// </summary>
    internal sealed class AdjustAttributionTracker : ISceneServiceLifetime
    {
        public const string Unavailable = "unavailable";

        private readonly AdjustRuntime _runtime;
        private readonly IAnalyticsService _analytics;
        private readonly Action<string> _warn;
        private CancellationTokenSource _lifetime;

        public AdjustAttributionTracker(AdjustRuntime runtime, IAnalyticsService analytics, Action<string> warn)
        {
            _runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));
            _analytics = analytics ?? throw new ArgumentNullException(nameof(analytics));
            _warn = warn ?? throw new ArgumentNullException(nameof(warn));
        }

        public UniTask InitializeAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (_lifetime == null)
            {
                _lifetime = new CancellationTokenSource();
                _runtime.AttributionChanged += OnAttributionChanged;
                if (_runtime.Attribution != null)
                {
                    OnAttributionChanged(_runtime.Attribution);
                }
            }

            return UniTask.CompletedTask;
        }

        public UniTask ShutdownAsync(CancellationToken cancellationToken = default)
        {
            if (_lifetime != null)
            {
                _runtime.AttributionChanged -= OnAttributionChanged;
                _lifetime.Cancel();
                _lifetime.Dispose();
                _lifetime = null;
            }

            return UniTask.CompletedTask;
        }

        internal void OnAttributionChanged(AdjustAttributionInfo attribution)
        {
            Set("ua_network", attribution.Network);
            Set("ua_campaign", attribution.Campaign);
            Set("ua_adgroup", attribution.Adgroup);
            Set("ua_creative", attribution.Creative);
            SetAttributionIdAsync(_lifetime.Token).Forget();
        }

        private async UniTaskVoid SetAttributionIdAsync(CancellationToken cancellationToken)
        {
            try
            {
                string adid = await _runtime.GetAdidAsync(cancellationToken);
                Set("attribution_id", adid);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                // The scope ended first; the next session writes the id.
            }
            catch (Exception exception)
            {
                _warn($"Adjust attribution id was not set: {exception.Message}");
            }
        }

        private void Set(string name, string value)
        {
            int length = _runtime.Settings.UserPropertyValueLength;
            string text = string.IsNullOrEmpty(value) ? Unavailable : value;
            _analytics.SetUserProperty(name, AnalyticsValue.FromString(
                text.Length > length ? text.Substring(0, length) : text));
        }
    }
}
