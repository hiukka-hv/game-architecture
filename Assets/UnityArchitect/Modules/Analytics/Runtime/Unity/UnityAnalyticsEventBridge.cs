using System;
using UnityArchitect.Platforms.Unity.Events;
using UnityArchitect.Systems.Analytics;

namespace UnityArchitect.Platforms.Unity.Analytics
{
    internal sealed class UnityAnalyticsEventBridge :
        IAnalyticsEventSource,
        IDisposable
    {
        private readonly AnalyticsEventRequestChannel _channel;
        private IScriptableSubscription _subscription;
        private bool _disposed;

        public event Action<AnalyticsEventRequest> Requested;

        public UnityAnalyticsEventBridge(
            AnalyticsEventRequestChannel channel)
        {
            _channel = channel
                ? channel
                : throw new ArgumentNullException(nameof(channel));
            _subscription = _channel.Subscribe(
                HandleRequest,
                owner: _channel,
                description: "Analytics service event bridge");
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _subscription?.Dispose();
            _subscription = null;
            Requested = null;
            _disposed = true;
        }

        private void HandleRequest(AnalyticsEventRequest request)
        {
            Requested?.Invoke(request);
        }
    }
}
