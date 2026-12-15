using System;
using UnityEngine;
using UnityArchitect.Systems.Presentation;

namespace Game.Shop
{
    /// <summary>
    /// One pack row of the Shop: title, rewards, price and, during a sale, the struck-through full price and the
    /// time left. Created by <see cref="ShopView"/> from its row template; raises the pack id when Buy is tapped.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ShopPackView : MonoBehaviour
    {
        [SerializeField]
        private MonoBehaviour titleText;

        [SerializeField]
        private MonoBehaviour rewardsText;

        [SerializeField]
        private MonoBehaviour priceText;

        [SerializeField, Tooltip("Shown only during a sale.")]
        private GameObject saleGroup;

        [SerializeField]
        private MonoBehaviour originalPriceText;

        [SerializeField]
        private MonoBehaviour saleEndsText;

        [SerializeField]
        private MonoBehaviour buyButton;

        private IActionButtonView _buyButton;
        private string _packId;

        public event Action<string> PurchaseRequested;

        public string PackId => _packId;

        public void Show(ShopPackItem item)
        {
            if (item == null)
            {
                throw new ArgumentNullException(nameof(item));
            }

            _packId = item.PackId;
            Text(titleText, nameof(titleText)).SetLiteralText(item.Title);
            Text(rewardsText, nameof(rewardsText)).SetLiteralText(item.Rewards);
            Text(priceText, nameof(priceText)).SetLiteralText(item.Price);
            bool onSale = item.OriginalPrice != null;
            if (saleGroup != null)
            {
                saleGroup.SetActive(onSale);
            }

            Text(originalPriceText, nameof(originalPriceText)).SetLiteralText(item.OriginalPrice ?? string.Empty);
            Text(saleEndsText, nameof(saleEndsText)).SetLiteralText(item.SaleEnds ?? string.Empty);
            Button().SetInteractable(item.IsInteractable);
            Button().SetBusy(item.IsBusy);
        }

        public void ValidateConfiguration()
        {
            Text(titleText, nameof(titleText));
            Text(rewardsText, nameof(rewardsText));
            Text(priceText, nameof(priceText));
            Text(originalPriceText, nameof(originalPriceText));
            Text(saleEndsText, nameof(saleEndsText));
            Button();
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

        private IUiTextContent Text(MonoBehaviour value, string field) =>
            value as IUiTextContent ?? throw Invalid(field, nameof(IUiTextContent));

        private InvalidOperationException Invalid(string field, string type) =>
            new InvalidOperationException($"Shop pack view '{name}' field '{field}' must implement {type}.");
    }
}
