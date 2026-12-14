using System.Threading.Tasks;
using GoogleMobileAds.Api;
using GoogleMobileAds.Ump.Api;
using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising.AdMob
{
    internal sealed class AdMobPendingShow
    {
        public AdMobAdvertisingPlacement Placement { get; }
        public AdvertisingShowRequest Request { get; }
        public TaskCompletionSource<AdvertisingShowResult> Completion { get; }
        public bool RewardEarned { get; set; }

        public AdMobPendingShow(AdMobAdvertisingPlacement placement, AdvertisingShowRequest request)
        {
            Placement = placement;
            Request = request;
            Completion = new TaskCompletionSource<AdvertisingShowResult>(
                TaskCreationOptions.RunContinuationsAsynchronously);
        }
    }
}
