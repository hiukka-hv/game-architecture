using System;
using static UnityArchitect.Core.Async.SafeEventInvoker;

namespace UnityArchitect.Systems.Advertising
{
    public sealed partial class AdvertisingGatewayRouter
    {
        private void HandleGatewayChanged(RouteState state, AdvertisingGatewaySnapshot snapshot)
        {
            AdvertisingGatewaySnapshot current = snapshot ??
                state.Route.Gateway.Current ??
                AdvertisingGatewaySnapshot.Uninitialized();
            AdvertisingGatewaySnapshot combined;

            lock (_sync)
            {
                if (_disposed)
                {
                    return;
                }

                state.Snapshot = current;
                _current = CreateSnapshotLocked();
                combined = _current;
            }

            NotifyChanged(combined);
        }

        private void HandleImpression(RouteState state, AdvertisingImpression value)
        {
            if (value != null && Owns(state, value.PlacementId))
            {
                InvokeSafely(ImpressionRecorded, value);
            }
        }

        private void HandleRevenue(RouteState state, AdvertisingRevenue value)
        {
            if (value != null && Owns(state, value.PlacementId))
            {
                InvokeSafely(RevenuePaid, value);
            }
        }

        private void HandleClick(RouteState state, AdvertisingClick value)
        {
            if (value != null && Owns(state, value.PlacementId))
            {
                InvokeSafely(ClickRecorded, value);
            }
        }

        private void HandleFailure(RouteState state, AdvertisingFailure value)
        {
            if (value != null &&
                ((value.PlacementId.Length == 0 && IsAlive()) ||
                 Owns(state, value.PlacementId)))
            {
                InvokeSafely(FailureReported, value);
            }
        }

        private void NotifyChanged(AdvertisingGatewaySnapshot snapshot)
        {
            if (IsAlive())
            {
                InvokeSafely(Changed, snapshot);
            }
        }
    }
}
