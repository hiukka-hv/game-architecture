using System;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using static UnityArchitect.Core.Async.TaskCancellation;
using Cysharp.Threading.Tasks;
using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising.MAX
{
    internal sealed partial class MaxAdvertisingGateway
    {
        private void RecreateBannerMainThread(MaxAdvertisingPlacement placement)
        {
            if (placement.IsCreated)
            {
                MaxSdk.DestroyBanner(placement.AdUnitId);
            }

            placement.IsCreated = true;
            var configuration = new MaxSdkBase.AdViewConfiguration(placement.Options.Position)
            {
                IsAdaptive = placement.Options.AdaptiveBanner
            };
            MaxSdk.CreateBanner(placement.AdUnitId, configuration);
            ConfigureAdViewRefreshMainThread(placement);
            MaxSdk.SetBannerPlacement(placement.AdUnitId, placement.Definition.Id);
            MaxSdk.SetBannerBackgroundColor(placement.AdUnitId, placement.Options.BannerBackgroundColor);
            MaxSdk.HideBanner(placement.AdUnitId);
            MaxSdk.StopBannerAutoRefresh(placement.AdUnitId);
            placement.IsVisible = false;
        }

        private void RecreateMRecMainThread(MaxAdvertisingPlacement placement)
        {
            if (placement.IsCreated)
            {
                MaxSdk.DestroyMRec(placement.AdUnitId);
            }

            placement.IsCreated = true;
            var configuration = new MaxSdkBase.AdViewConfiguration(placement.Options.Position);
            MaxSdk.CreateMRec(placement.AdUnitId, configuration);
            ConfigureAdViewRefreshMainThread(placement);
            MaxSdk.SetMRecPlacement(placement.AdUnitId, placement.Definition.Id);
            MaxSdk.HideMRec(placement.AdUnitId);
            MaxSdk.StopMRecAutoRefresh(placement.AdUnitId);
            placement.IsVisible = false;
        }

        private static bool IsReadyMainThread(MaxAdvertisingPlacement placement)
        {
            switch (placement.Definition.Format)
            {
                case AdvertisingFormat.Interstitial:
                    return MaxSdk.IsInterstitialReady(placement.AdUnitId);
                case AdvertisingFormat.Rewarded:
                    return MaxSdk.IsRewardedAdReady(placement.AdUnitId);
                case AdvertisingFormat.AppOpen:
                    return MaxSdk.IsAppOpenAdReady(placement.AdUnitId);
                default:
                    return false;
            }
        }

        private static void ShowMainThread(MaxAdvertisingPlacement placement)
        {
            switch (placement.Definition.Format)
            {
                case AdvertisingFormat.Interstitial:
                    MaxSdk.ShowInterstitial(placement.AdUnitId, placement.Definition.Id);
                    break;
                case AdvertisingFormat.Rewarded:
                    MaxSdk.ShowRewardedAd(placement.AdUnitId, placement.Definition.Id);
                    break;
                case AdvertisingFormat.AppOpen:
                    MaxSdk.ShowAppOpenAd(placement.AdUnitId, placement.Definition.Id);
                    break;
                default:
                    throw new InvalidOperationException("MAX placement is not full-screen.");
            }
        }

        private static void ShowAdViewMainThread(MaxAdvertisingPlacement placement)
        {
            if (placement.Definition.Format == AdvertisingFormat.Banner)
            {
                MaxSdk.ShowBanner(placement.AdUnitId);

                if (placement.Options.AdViewRefreshMode !=
                    MaxAdvertisingAdViewRefreshMode.Disabled)
                {
                    MaxSdk.StartBannerAutoRefresh(placement.AdUnitId);
                }

                return;
            }

            MaxSdk.ShowMRec(placement.AdUnitId);

            if (placement.Options.AdViewRefreshMode !=
                MaxAdvertisingAdViewRefreshMode.Disabled)
            {
                MaxSdk.StartMRecAutoRefresh(placement.AdUnitId);
            }
        }

        private static void ConfigureAdViewRefreshMainThread(MaxAdvertisingPlacement placement)
        {
            if (placement.Options.AdViewRefreshMode !=
                MaxAdvertisingAdViewRefreshMode.CustomInterval)
            {
                return;
            }

            string value = placement.Options
                .CustomAdViewRefreshIntervalSeconds
                .ToString("0.###", CultureInfo.InvariantCulture);

            if (placement.Definition.Format == AdvertisingFormat.Banner)
            {
                MaxSdk.SetBannerExtraParameter(placement.AdUnitId, "ad_refresh_seconds", value);
                return;
            }

            MaxSdk.SetMRecExtraParameter(placement.AdUnitId, "ad_refresh_seconds", value);
        }

        private static void HideAdViewMainThread(MaxAdvertisingPlacement placement)
        {
            if (!placement.IsCreated)
            {
                return;
            }

            if (placement.Definition.Format == AdvertisingFormat.Banner)
            {
                MaxSdk.StopBannerAutoRefresh(placement.AdUnitId);
                MaxSdk.HideBanner(placement.AdUnitId);
                return;
            }

            MaxSdk.StopMRecAutoRefresh(placement.AdUnitId);
            MaxSdk.HideMRec(placement.AdUnitId);
        }

        private static void DestroyAdViewMainThread(MaxAdvertisingPlacement placement)
        {
            if (!placement.IsCreated)
            {
                return;
            }

            if (placement.Definition.Format == AdvertisingFormat.Banner)
            {
                MaxSdk.StopBannerAutoRefresh(placement.AdUnitId);
                MaxSdk.DestroyBanner(placement.AdUnitId);
                return;
            }

            MaxSdk.StopMRecAutoRefresh(placement.AdUnitId);
            MaxSdk.DestroyMRec(placement.AdUnitId);
        }

        private static void DestroyAdViews(
            System.Collections.Generic.IReadOnlyList<
                MaxAdvertisingPlacement> placements)
        {
            for (int index = 0; index < placements.Count; index++)
            {
                MaxAdvertisingPlacement placement = placements[index];

                try
                {
                    if (placement.Definition.Format ==
                        AdvertisingFormat.Banner)
                    {
                        MaxSdk.DestroyBanner(placement.AdUnitId);
                    }
                    else
                    {
                        MaxSdk.DestroyMRec(placement.AdUnitId);
                    }
                }
                catch
                {
                    // Disposal is best effort and must stay idempotent.
                }
            }
        }
    }
}
