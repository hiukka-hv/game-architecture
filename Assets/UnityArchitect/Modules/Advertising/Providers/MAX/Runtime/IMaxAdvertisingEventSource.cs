using System;

namespace UnityArchitect.Platforms.Unity.Advertising.MAX
{
    /// <summary>
    /// Raw AppLovin MAX SDK callbacks, abstracted so the gateway can be tested without the SDK.
    /// </summary>
    public interface IMaxAdvertisingEventSource
    {
        /// <summary>Raised when an ad finishes loading.</summary>
        event Action<MaxAdEvent> AdLoaded;
        /// <summary>Raised when loading fails.</summary>
        event Action<MaxAdErrorEvent> AdLoadFailed;
        /// <summary>Raised when an ad appears.</summary>
        event Action<MaxAdEvent> AdDisplayed;
        /// <summary>Raised when an ad fails to appear.</summary>
        event Action<MaxAdErrorEvent> AdDisplayFailed;
        /// <summary>Raised when an ad closes.</summary>
        event Action<MaxAdEvent> AdHidden;
        /// <summary>Raised on a click.</summary>
        event Action<MaxAdEvent> AdClicked;
        /// <summary>Raised when the SDK reports revenue.</summary>
        event Action<MaxAdRevenueEvent> AdRevenuePaid;
        /// <summary>Raised when the user earns a reward.</summary>
        event Action<MaxAdRewardEvent> AdReceivedReward;
        /// <summary>Raised when an ad expands.</summary>
        event Action<MaxAdEvent> AdExpanded;
        /// <summary>Raised when an ad collapses.</summary>
        event Action<MaxAdEvent> AdCollapsed;
    }
}
