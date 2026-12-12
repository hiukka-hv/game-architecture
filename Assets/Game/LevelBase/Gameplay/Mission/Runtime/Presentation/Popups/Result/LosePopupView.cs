using System;
using UnityEngine;
using UnityArchitect.Systems.Presentation;
using Game.Gameplay;

namespace Game.Mission
{
    /// <summary>The popup shown after a lost level: result text, a new attempt and the way back.</summary>
    [DisallowMultipleComponent]
    public sealed class LosePopupView : ResultPopupViewBase
    {
        [SerializeField]
        private MonoBehaviour retryButton;

        private IActionButtonView _retryButton;

        public event Action RetryRequested;

        public void SetRetryBusy(bool isBusy)
        {
            ResolveReferences();
            _retryButton.SetBusy(isBusy);
        }

        public void SetRetryInteractable(bool isInteractable)
        {
            ResolveReferences();
            _retryButton.SetInteractable(isInteractable);
        }

        protected override void ResolveReferences()
        {
            base.ResolveReferences();
            _retryButton = Resolve<IActionButtonView>(retryButton, nameof(retryButton));
        }

        protected override void Listen()
        {
            base.Listen();
            _retryButton.Clicked += OnRetryClicked;
        }

        protected override void StopListening()
        {
            base.StopListening();
            _retryButton.Clicked -= OnRetryClicked;
        }

        private void OnRetryClicked() =>
            RetryRequested?.Invoke();
    }
}
