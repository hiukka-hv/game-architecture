using System;
using System.Collections.Generic;
using System.Linq;
using Game.Rewards;
using UnityArchitect.Platforms.Unity.UGUI.Presentation;
using UnityEngine;
using UnityArchitect.Systems.Presentation;

namespace Game.Shop
{
    /// <summary>
    /// One pack row of the Shop: title, rewards, price and, during a sale, the struck-through full price and the
    /// time left. A row drawn from art can leave the texts empty and show the pack's icon, its currency amount and
    /// one icon per reward instead. Created by <see cref="ShopView"/> from a row template; raises the pack id when
    /// Buy is tapped.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ShopPackView : MonoBehaviour
    {
        [SerializeField, Tooltip("The Shop style this template draws, the pack's Shop Style; empty for the default.")]
        private string style;

        [SerializeField, Tooltip("Optional; a row whose title is art leaves it empty.")]
        private MonoBehaviour titleText;

        [SerializeField, Tooltip("Optional; the rewards as one line, such as 100 Coins + 1 shuffle.")]
        private MonoBehaviour rewardsText;

        [SerializeField, Tooltip("Optional; shows the pack's icon. A pack without one keeps the art in the prefab.")]
        private UGuiImageSlot icon;

        [SerializeField, Tooltip("Optional; the pack's currency amount, such as 4400 on a coin pile.")]
        private MonoBehaviour currencyAmountText;

        [SerializeField, Min(0), Tooltip("Currency amounts from this value up are shortened; 0 shows them in full.")]
        private long compactFrom;

        [SerializeField, Tooltip("Optional; parent of one reward view per reward.")]
        private RectTransform rewardList;

        [SerializeField, Tooltip("Inactive reward view copied for each reward in the list.")]
        private ShopRewardView rewardTemplate;

        [SerializeField, Tooltip("Off lists only the rewards that are not currencies, when the currency amount " +
            "already shows them.")]
        private bool listCurrencies = true;

        [SerializeField]
        private MonoBehaviour priceText;

        [SerializeField, Tooltip("Shown only during a sale.")]
        private GameObject saleGroup;

        [SerializeField, Tooltip("Optional; the full price struck through during a sale.")]
        private MonoBehaviour originalPriceText;

        [SerializeField, Tooltip("Optional; when the sale ends.")]
        private MonoBehaviour saleEndsText;

        [SerializeField]
        private MonoBehaviour buyButton;

        private readonly List<ShopRewardView> _rewards = new List<ShopRewardView>();
        private IActionButtonView _buyButton;
        private string _packId;

        public event Action<string> PurchaseRequested;

        public string PackId => _packId;

        public string Style => style ?? string.Empty;

        public void Show(ShopPackItem item)
        {
            if (item == null)
            {
                throw new ArgumentNullException(nameof(item));
            }

            _packId = item.PackId;
            OptionalText(titleText, nameof(titleText))?.SetLiteralText(item.Title);
            OptionalText(rewardsText, nameof(rewardsText))?.SetLiteralText(item.Rewards);
            if (icon != null && item.Icon != null)
            {
                icon.Set(item.Icon);
            }

            ShowCurrencyAmount(item);
            ShowRewards(item);
            Text(priceText, nameof(priceText)).SetLiteralText(item.Price);
            bool onSale = item.OriginalPrice != null;
            if (saleGroup != null)
            {
                saleGroup.SetActive(onSale);
            }

            OptionalText(originalPriceText, nameof(originalPriceText))
                ?.SetLiteralText(item.OriginalPrice ?? string.Empty);
            OptionalText(saleEndsText, nameof(saleEndsText))?.SetLiteralText(item.SaleEnds ?? string.Empty);
            Button().SetInteractable(item.IsInteractable);
            Button().SetBusy(item.IsBusy);
        }

        public void ValidateConfiguration()
        {
            OptionalText(titleText, nameof(titleText));
            OptionalText(rewardsText, nameof(rewardsText));
            OptionalText(currencyAmountText, nameof(currencyAmountText));
            if (rewardList != null)
            {
                (rewardTemplate != null ? rewardTemplate : throw Invalid(nameof(rewardTemplate),
                    nameof(ShopRewardView))).ValidateConfiguration();
            }
            Text(priceText, nameof(priceText));
            OptionalText(originalPriceText, nameof(originalPriceText));
            OptionalText(saleEndsText, nameof(saleEndsText));
            Button();
        }

        private void Awake()
        {
            if (rewardTemplate != null)
            {
                rewardTemplate.gameObject.SetActive(false);
            }
        }

        private void ShowCurrencyAmount(ShopPackItem item)
        {
            IUiTextContent text = OptionalText(currencyAmountText, nameof(currencyAmountText));
            if (text != null)
            {
                long amount = item.RewardItems.Where(reward => reward.IsCurrency).Sum(reward => reward.Amount);
                text.SetLiteralText(amount > 0 ? WalletAmountFormat.Format(amount, compactFrom) : string.Empty);
            }
        }

        private void ShowRewards(ShopPackItem item)
        {
            if (rewardList == null || rewardTemplate == null)
            {
                return;
            }

            List<ShopRewardItem> shown = item.RewardItems
                .Where(reward => reward.Icon != null && (listCurrencies || !reward.IsCurrency))
                .ToList();
            while (_rewards.Count < shown.Count)
            {
                ShopRewardView view = Instantiate(rewardTemplate, rewardList);
                view.name = rewardTemplate.name;
                _rewards.Add(view);
            }

            for (int i = 0; i < _rewards.Count; i++)
            {
                bool used = i < shown.Count;
                _rewards[i].gameObject.SetActive(used);
                if (used)
                {
                    _rewards[i].Show(shown[i]);
                }
            }
        }

        private void OnEnable() => Button().Clicked += OnBuyClicked;

        private void OnDisable() => Button().Clicked -= OnBuyClicked;

        private void OnBuyClicked()
        {
            if (_packId != null)
            {
                PurchaseRequested?.Invoke(_packId);
            }
        }

        private IActionButtonView Button() =>
            _buyButton ?? (_buyButton = buyButton as IActionButtonView ?? throw Invalid(nameof(buyButton),
                nameof(IActionButtonView)));

        private IUiTextContent OptionalText(MonoBehaviour value, string field) =>
            value == null ? null : Text(value, field);

        private IUiTextContent Text(MonoBehaviour value, string field) =>
            value as IUiTextContent ?? throw Invalid(field, nameof(IUiTextContent));

        private InvalidOperationException Invalid(string field, string type) =>
            new InvalidOperationException($"Shop pack view '{name}' field '{field}' must implement {type}.");
    }
}
