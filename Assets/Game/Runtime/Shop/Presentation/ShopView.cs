using System;
using UnityEngine;
using UnityArchitect.Systems.Presentation;

namespace Game.Shop
{
    [DisallowMultipleComponent]
    public sealed class ShopView : MonoBehaviour, IShopView
    {
        [SerializeField]
        private MonoBehaviour productTitleText;

        [SerializeField]
        private MonoBehaviour productDescriptionText;

        [SerializeField]
        private MonoBehaviour priceText;

        [SerializeField]
        private MonoBehaviour statusText;

        [SerializeField]
        private MonoBehaviour purchaseButton;

        [SerializeField]
        private MonoBehaviour restoreButton;

        [SerializeField]
        private MonoBehaviour closeButton;

        private IUiTextContent _productTitleText;
        private IUiTextContent _productDescriptionText;
        private IUiTextContent _priceText;
        private IUiTextContent _statusText;
        private IActionButtonView _purchaseButton;
        private IActionButtonView _restoreButton;
        private IActionButtonView _closeButton;
        private bool _isListening;

        public event Action PurchaseRequested;
        public event Action RestoreRequested;
        public event Action CloseRequested;

        public void ValidateConfiguration()
        {
            ResolveReferences();
        }

        public void SetProductTitle(string value)
        {
            ResolveReferences();
            _productTitleText.SetLiteralText(value);
        }

        public void SetProductDescription(string value)
        {
            ResolveReferences();
            _productDescriptionText.SetLiteralText(value);
        }

        public void SetPrice(string value)
        {
            ResolveReferences();
            _priceText.SetLiteralText(value);
        }

        public void SetStatus(string value)
        {
            ResolveReferences();
            _statusText.SetLiteralText(value);
        }

        public void SetPurchaseBusy(bool isBusy) =>
            ResolvePurchaseButton().SetBusy(isBusy);

        public void SetRestoreBusy(bool isBusy) =>
            ResolveRestoreButton().SetBusy(isBusy);

        public void SetCloseBusy(bool isBusy) =>
            ResolveCloseButton().SetBusy(isBusy);

        public void SetPurchaseInteractable(bool isInteractable) =>
            ResolvePurchaseButton().SetInteractable(isInteractable);

        public void SetRestoreInteractable(bool isInteractable) =>
            ResolveRestoreButton().SetInteractable(isInteractable);

        public void SetCloseInteractable(bool isInteractable) =>
            ResolveCloseButton().SetInteractable(isInteractable);

        private void OnEnable()
        {
            if (_isListening)
            {
                return;
            }

            ResolveReferences();
            _purchaseButton.Clicked += OnPurchaseClicked;
            _restoreButton.Clicked += OnRestoreClicked;
            _closeButton.Clicked += OnCloseClicked;
            _isListening = true;
        }

        private void OnDisable()
        {
            if (!_isListening)
            {
                return;
            }

            _purchaseButton.Clicked -= OnPurchaseClicked;
            _restoreButton.Clicked -= OnRestoreClicked;
            _closeButton.Clicked -= OnCloseClicked;
            _isListening = false;
        }

        private void ResolveReferences()
        {
            _productTitleText = Resolve<IUiTextContent>(
                productTitleText,
                nameof(productTitleText));
            _productDescriptionText = Resolve<IUiTextContent>(
                productDescriptionText,
                nameof(productDescriptionText));
            _priceText = Resolve<IUiTextContent>(
                priceText,
                nameof(priceText));
            _statusText = Resolve<IUiTextContent>(
                statusText,
                nameof(statusText));
            _purchaseButton = Resolve<IActionButtonView>(
                purchaseButton,
                nameof(purchaseButton));
            _restoreButton = Resolve<IActionButtonView>(
                restoreButton,
                nameof(restoreButton));
            _closeButton = Resolve<IActionButtonView>(
                closeButton,
                nameof(closeButton));
        }

        private IActionButtonView ResolvePurchaseButton()
        {
            ResolveReferences();
            return _purchaseButton;
        }

        private IActionButtonView ResolveRestoreButton()
        {
            ResolveReferences();
            return _restoreButton;
        }

        private IActionButtonView ResolveCloseButton()
        {
            ResolveReferences();
            return _closeButton;
        }

        private T Resolve<T>(MonoBehaviour value, string fieldName)
            where T : class
        {
            if (value is T resolved)
            {
                return resolved;
            }

            throw new InvalidOperationException(
                $"Shop view '{name}' field '{fieldName}' must implement " +
                $"{typeof(T).Name}.");
        }

        private void OnPurchaseClicked() => PurchaseRequested?.Invoke();

        private void OnRestoreClicked() => RestoreRequested?.Invoke();

        private void OnCloseClicked() => CloseRequested?.Invoke();
    }
}
