using System;
using UnityArchitect.Platforms.Unity.MVP;
using UnityArchitect.Systems.Presentation;
using UnityEngine;

namespace Game.Shop
{
    /// <summary>
    /// A popup that sells one pack: the pack row (rewards, price, buy button) and a close button. Raises the row's
    /// purchase and <see cref="CloseRequested"/>; holds no rules. Main thread only.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PackOfferPopupView : MonoBehaviour, IPresenterView
    {
        [SerializeField, Tooltip("Draws the pack's rewards and price and raises its purchase.")]
        private ShopPackView pack;

        [SerializeField, Tooltip("The close button; it must implement IActionButtonView.")]
        private MonoBehaviour closeButton;

        public event Action CloseRequested;

        public void ValidateConfiguration()
        {
            if (pack == null)
            {
                throw new InvalidOperationException($"Pack offer popup '{name}' has no pack row.");
            }

            pack.ValidateConfiguration();
            CloseButton();
        }

        /// <summary>The pack's row: its rewards, price and buy button.</summary>
        public ShopPackView Pack => pack;

        public void SetCloseInteractable(bool interactable) => CloseButton().SetInteractable(interactable);

        private void OnEnable()
        {
            CloseButton().Clicked += OnCloseClicked;
        }

        private void OnDisable()
        {
            CloseButton().Clicked -= OnCloseClicked;
        }

        private void OnCloseClicked() => CloseRequested?.Invoke();

        private IActionButtonView CloseButton() => closeButton as IActionButtonView
            ?? throw new InvalidOperationException($"Pack offer popup '{name}' needs a close button that implements " +
                $"{nameof(IActionButtonView)}.");
    }
}
