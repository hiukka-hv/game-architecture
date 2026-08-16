using System;
using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising.MAX
{
    internal sealed partial class MaxAdvertisingGateway
    {
        public event Action<MaxAdEvent> AdLoaded;
        public event Action<MaxAdErrorEvent> AdLoadFailed;
        public event Action<MaxAdEvent> AdDisplayed;
        public event Action<MaxAdErrorEvent> AdDisplayFailed;
        public event Action<MaxAdEvent> AdHidden;
        public event Action<MaxAdEvent> AdClicked;
        public event Action<MaxAdRevenueEvent> AdRevenuePaid;
        public event Action<MaxAdRewardEvent> AdReceivedReward;
        public event Action<MaxAdEvent> AdExpanded;
        public event Action<MaxAdEvent> AdCollapsed;

        private void PublishAdEvent(
            Action<MaxAdEvent> handlers,
            string adUnitId,
            AdvertisingFormat format,
            MaxSdkBase.AdInfo adInfo)
        {
            string networkName = adInfo?.NetworkName;
            string networkPlacement = adInfo?.NetworkPlacement;
            string creativeIdentifier = adInfo?.CreativeIdentifier;
            string sdkPlacement = adInfo?.Placement;
            string dspName = adInfo?.DspName;
            long latency = adInfo?.LatencyMillis ?? 0L;

            DispatchToMainThread(
                () =>
                {
                    if (TryCreateProviderEvent(
                            adUnitId,
                            format,
                            networkName,
                            networkPlacement,
                            creativeIdentifier,
                            sdkPlacement,
                            dspName,
                            latency,
                            out MaxAdEvent value))
                    {
                        InvokeSafely(handlers, value);
                    }
                });
        }

        private void PublishErrorEvent(
            Action<MaxAdErrorEvent> handlers,
            string adUnitId,
            AdvertisingFormat format,
            MaxSdkBase.ErrorInfo error,
            MaxSdkBase.AdInfo adInfo = null)
        {
            string errorCode = error?.Code.ToString();
            string message = error?.Message;
            int mediatedCode = error?.MediatedNetworkErrorCode ?? 0;
            string mediatedMessage = error?.MediatedNetworkErrorMessage;
            string networkName = adInfo?.NetworkName;
            string networkPlacement = adInfo?.NetworkPlacement;
            string creativeIdentifier = adInfo?.CreativeIdentifier;
            string sdkPlacement = adInfo?.Placement;
            string dspName = adInfo?.DspName;
            long latency = error?.LatencyMillis ?? adInfo?.LatencyMillis ?? 0L;

            DispatchToMainThread(
                () =>
                {
                    if (TryCreateProviderEvent(
                            adUnitId,
                            format,
                            networkName,
                            networkPlacement,
                            creativeIdentifier,
                            sdkPlacement,
                            dspName,
                            latency,
                            out MaxAdEvent source))
                    {
                        InvokeSafely(
                            handlers,
                            new MaxAdErrorEvent(
                                source,
                                errorCode,
                                message,
                                mediatedCode,
                                mediatedMessage));
                    }
                });
        }

        private void PublishRevenueEvent(
            string adUnitId,
            AdvertisingFormat format,
            MaxSdkBase.AdInfo adInfo)
        {
            double revenue = adInfo?.Revenue ?? -1d;
            string precision = adInfo?.RevenuePrecision;
            string networkName = adInfo?.NetworkName;
            string networkPlacement = adInfo?.NetworkPlacement;
            string creativeIdentifier = adInfo?.CreativeIdentifier;
            string sdkPlacement = adInfo?.Placement;
            string dspName = adInfo?.DspName;
            long latency = adInfo?.LatencyMillis ?? 0L;

            DispatchToMainThread(
                () =>
                {
                    if (TryCreateProviderEvent(
                            adUnitId,
                            format,
                            networkName,
                            networkPlacement,
                            creativeIdentifier,
                            sdkPlacement,
                            dspName,
                            latency,
                            out MaxAdEvent source))
                    {
                        InvokeSafely(
                            AdRevenuePaid,
                            new MaxAdRevenueEvent(
                                source,
                                revenue,
                                precision));
                    }
                });
        }

        private void PublishRewardEvent(
            string adUnitId,
            MaxSdkBase.Reward reward,
            MaxSdkBase.AdInfo adInfo)
        {
            string label = reward.Label;
            int amount = reward.Amount;
            string networkName = adInfo?.NetworkName;
            string networkPlacement = adInfo?.NetworkPlacement;
            string creativeIdentifier = adInfo?.CreativeIdentifier;
            string sdkPlacement = adInfo?.Placement;
            string dspName = adInfo?.DspName;
            long latency = adInfo?.LatencyMillis ?? 0L;

            DispatchToMainThread(
                () =>
                {
                    if (TryCreateProviderEvent(
                            adUnitId,
                            AdvertisingFormat.Rewarded,
                            networkName,
                            networkPlacement,
                            creativeIdentifier,
                            sdkPlacement,
                            dspName,
                            latency,
                            out MaxAdEvent source))
                    {
                        InvokeSafely(
                            AdReceivedReward,
                            new MaxAdRewardEvent(source, label, amount));
                    }
                });
        }

        private bool TryCreateProviderEvent(
            string adUnitId,
            AdvertisingFormat format,
            string networkName,
            string networkPlacement,
            string creativeIdentifier,
            string sdkPlacement,
            string dspName,
            long latency,
            out MaxAdEvent value)
        {
            lock (_sync)
            {
                if (!TryGetPlacementLocked(
                        adUnitId,
                        format,
                        out MaxAdvertisingPlacement placement))
                {
                    value = null;
                    return false;
                }

                value = new MaxAdEvent(
                    placement.Definition.Id,
                    placement.Definition.FormatKey,
                    adUnitId,
                    networkName,
                    networkPlacement,
                    creativeIdentifier,
                    sdkPlacement,
                    dspName,
                    latency);
                return true;
            }
        }
    }
}
