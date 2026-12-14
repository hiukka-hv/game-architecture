using System;

namespace UnityArchitect.Platforms.Unity.Advertising.AdMob
{
    /// <summary>
    /// Raw AdMob SDK callbacks, abstracted so the gateway can be tested without the SDK.
    /// </summary>
    public interface IAdMobAdvertisingEventSource
    {
        /// <summary>Raised when an ad finishes loading.</summary>
        event Action<AdMobAdEvent> AdLoaded;
        /// <summary>Raised when loading fails.</summary>
        event Action<AdMobAdErrorEvent> AdLoadFailed;
        /// <summary>Raised when the SDK reports revenue.</summary>
        event Action<AdMobAdPaidEvent> AdPaid;
        /// <summary>Raised on an impression.</summary>
        event Action<AdMobAdEvent> AdImpressionRecorded;
        /// <summary>Raised on a click.</summary>
        event Action<AdMobAdEvent> AdClicked;
        /// <summary>Raised when a full-screen ad opens.</summary>
        event Action<AdMobAdEvent> AdFullScreenContentOpened;
        /// <summary>Raised when a full-screen ad closes.</summary>
        event Action<AdMobAdEvent> AdFullScreenContentClosed;
        /// <summary>Raised when a full-screen ad fails to open.</summary>
        event Action<AdMobAdErrorEvent> AdFullScreenContentFailed;
        /// <summary>Raised when the user earns a reward.</summary>
        event Action<AdMobRewardEvent> UserEarnedReward;
    }
}
