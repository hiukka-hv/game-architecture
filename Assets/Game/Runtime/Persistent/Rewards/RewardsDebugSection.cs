using System;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Game.GameDebug;
using UnityArchitect.Core.Diagnostics;

namespace Game.Rewards
{
    /// <summary>
    /// Debug popup section: shows every currency balance and grants or spends any reward kind. Grants use the
    /// <see cref="RewardSource.Debug"/> source, so analytics never counts them as real earnings.
    /// </summary>
    internal sealed class RewardsDebugSection : IGameDebugSection
    {
        private readonly RewardService _rewards;
        private readonly Wallet _wallet;
        private readonly RewardsConfig _config;
        private string _kind = "coin";
        private string _amount = "100";

        public RewardsDebugSection(RewardService rewards, Wallet wallet, RewardsConfig config)
        {
            _rewards = rewards ?? throw new ArgumentNullException(nameof(rewards));
            _wallet = wallet ?? throw new ArgumentNullException(nameof(wallet));
            _config = config ?? throw new ArgumentNullException(nameof(config));
        }

        public int Order => 100;

        public DebugPage CreatePage()
        {
            var page = new DebugPageBuilder("rewards", "Rewards");
            foreach (RewardsConfig.Currency currency in _config.Currencies)
            {
                string id = currency.id;
                page.Value(id, () => _wallet.BalanceOf(id).ToString("N0", CultureInfo.InvariantCulture));
            }

            return page
                .TextField("Kind", () => _kind, value => _kind = value?.Trim() ?? string.Empty, "coin, booster_shuffle…")
                .TextField("Amount", () => _amount, value => _amount = value?.Trim() ?? string.Empty, "100")
                .Button("Grant", GrantAsync)
                .Button("Spend", SpendAsync, destructive: true)
                .Build();
        }

        private Task GrantAsync(CancellationToken token)
        {
            var item = new RewardItem(_kind, Amount());
            if (!_rewards.CanGrant(item.Kind))
            {
                throw new InvalidOperationException($"Nothing stores '{item.Kind}' in this game.");
            }

            return _rewards.GrantAsync(RewardGrant.Once(RewardSource.Debug, new[] { item }, "debug_popup"), token);
        }

        private async Task SpendAsync(CancellationToken token)
        {
            if (!await _wallet.TrySpendAsync(_kind, Amount(), SpendReason.Debug, "debug_popup", token))
            {
                throw new InvalidOperationException($"Not enough {_kind}.");
            }
        }

        private long Amount()
        {
            if (!long.TryParse(_amount, NumberStyles.Integer, CultureInfo.InvariantCulture, out long amount)
                || amount <= 0)
            {
                throw new FormatException($"'{_amount}' is not a positive whole number.");
            }

            return amount;
        }
    }
}
