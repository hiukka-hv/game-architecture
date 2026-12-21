using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Game.GameDebug;
using UnityArchitect.Core.Diagnostics;

namespace Game.Rewards
{
    /// <summary>
    /// Debug popup section: shows every currency balance, picks any reward kind the handlers name and grants or
    /// spends an amount of it. Grants use the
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

            IReadOnlyList<string> kinds = _rewards.Kinds;
            if (kinds.Count > 0 && !kinds.Contains(_kind))
            {
                _kind = kinds[0];
            }

            return page
                .Control(new DebugChoice("Kind", () => kinds, () => IndexOf(kinds, _kind),
                    index => _kind = kinds[index]))
                .NumberField("Amount", () => _amount, value => _amount = value?.Trim() ?? string.Empty, "100")
                .Control(new DebugActionRow("Presets", Preset("10"), Preset("100"), Preset("1000")))
                .Control(new DebugActionRow("Apply", new DebugButton("Grant", GrantAsync),
                    new DebugButton("Spend", SpendAsync, isDestructive: true)))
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

        private DebugButton Preset(string amount) => new DebugButton(amount, _ =>
        {
            _amount = amount;
            return Task.CompletedTask;
        });

        private async Task SpendAsync(CancellationToken token)
        {
            if (!_config.CurrencyIds.Contains(_kind))
            {
                throw new InvalidOperationException($"Only currencies can be spent; '{_kind}' is not one.");
            }

            if (!await _wallet.TrySpendAsync(_kind, Amount(), SpendReason.Debug, "debug_popup", token))
            {
                throw new InvalidOperationException($"Not enough {_kind}.");
            }
        }

        private static int IndexOf(IReadOnlyList<string> kinds, string kind)
        {
            for (int index = 0; index < kinds.Count; index++)
            {
                if (kinds[index] == kind)
                {
                    return index;
                }
            }

            return 0;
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
