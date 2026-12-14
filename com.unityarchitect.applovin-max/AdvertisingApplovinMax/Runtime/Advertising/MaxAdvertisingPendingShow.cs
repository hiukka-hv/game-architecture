using System;
using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising.MAX
{
    internal sealed class MaxAdvertisingPendingShow
    {
        public AdvertisingShowRequest Request { get; }
        public MaxAdvertisingPlacement Placement { get; }
        public System.Threading.Tasks.TaskCompletionSource<
            AdvertisingShowResult> Completion { get; }
        public bool RewardEarned { get; set; }
        public bool DispatchStarted { get; set; }

        internal bool AcceptsCallback(MaxAdvertisingPendingShow receivedOwner, string adUnitId, AdvertisingFormat format)
        {
            return DispatchStarted && ReferenceEquals(this, receivedOwner) &&
                string.Equals(Placement.AdUnitId, adUnitId, StringComparison.Ordinal) && Placement.Definition.Format == format;
        }

        public MaxAdvertisingPendingShow(AdvertisingShowRequest request, MaxAdvertisingPlacement placement)
        {
            Request = request;
            Placement = placement;
            Completion = new System.Threading.Tasks.TaskCompletionSource<
                AdvertisingShowResult>(System.Threading.Tasks.TaskCreationOptions .RunContinuationsAsynchronously);
        }
    }
}
