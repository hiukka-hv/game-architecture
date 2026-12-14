using UnityArchitect.Platforms.Unity.MVP;

namespace Game.Rewards
{
    /// <summary>Shows the balance of one currency.</summary>
    public interface IWalletBalanceView : IPresenterView
    {
        string Currency { get; }

        void ShowBalance(long amount);
    }
}
