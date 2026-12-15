using UnityEngine;
using UnityArchitect.Platforms.Unity.MVP;

namespace Game.Rewards
{
    /// <summary>Shows the balance of one currency.</summary>
    public interface IWalletBalanceView : IPresenterView
    {
        string Currency { get; }

        /// <summary>Where earned rewards fly to, such as the counter's icon.</summary>
        RectTransform Anchor { get; }

        void ShowBalance(long amount);
    }
}
