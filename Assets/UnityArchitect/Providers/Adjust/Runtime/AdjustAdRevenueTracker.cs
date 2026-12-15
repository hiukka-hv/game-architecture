using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Platforms.Unity.Adjust
{
    /// <summary>
    /// Sends every paid ad impression's revenue to Adjust, with the network and the game's placement. Subscribes
    /// while its scope lives.
    /// </summary>
    internal sealed class AdjustAdRevenueTracker : ISceneServiceLifetime
    {
        private readonly IAdvertisingService _advertising;
        private readonly AdjustRuntime _runtime;
        private readonly Action<string> _warn;
        private bool _subscribed;

        public AdjustAdRevenueTracker(IAdvertisingService advertising, AdjustRuntime runtime, Action<string> warn)
        {
            _advertising = advertising ?? throw new ArgumentNullException(nameof(advertising));
            _runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));
            _warn = warn ?? throw new ArgumentNullException(nameof(warn));
        }

        public UniTask InitializeAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!_subscribed)
            {
                _advertising.RevenuePaid += OnRevenuePaid;
                _subscribed = true;
            }

            return UniTask.CompletedTask;
        }

        public UniTask ShutdownAsync(CancellationToken cancellationToken = default)
        {
            if (_subscribed)
            {
                _advertising.RevenuePaid -= OnRevenuePaid;
                _subscribed = false;
            }

            return UniTask.CompletedTask;
        }

        private void OnRevenuePaid(AdvertisingRevenue revenue) => Track(_runtime, revenue, _warn);

        /// <summary>Sends one paid impression to Adjust under its provider's ad revenue source.</summary>
        internal static void Track(AdjustRuntime runtime, AdvertisingRevenue revenue, Action<string> warn)
        {
            string source = runtime.Settings.AdRevenueSourceOf(revenue.ProviderKey);
            if (source == null)
            {
                warn($"Adjust has no ad revenue source for ads provider '{revenue.ProviderKey}'; " +
                    "add it to the Adjust settings.");
                return;
            }

            string currency = string.IsNullOrEmpty(revenue.CurrencyCode) ? "USD" : revenue.CurrencyCode;
            runtime.TrackAdRevenue(new AdjustAdRevenueRequest(source, (double)revenue.Value, currency)
            {
                Network = revenue.Network,
                Placement = revenue.PlacementId,
            });
        }
    }
}
