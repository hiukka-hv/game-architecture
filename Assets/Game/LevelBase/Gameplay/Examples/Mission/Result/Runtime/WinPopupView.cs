using System;
using UnityEngine;
using UnityArchitect.Systems.Presentation;
using Game.Gameplay;

namespace Game.Mission
{
    [DisallowMultipleComponent]
    public sealed class WinPopupView : ResultPopupViewBase
    {
        [SerializeField]
        private MonoBehaviour rewardStatusText;

        [SerializeField]
        private MonoBehaviour rewardButton;

        [SerializeField]
        private MonoBehaviour nextButton;

        private ILocalizedUiTextContent _rewardStatusText;
        private IActionButtonView _rewardButton;
        private IActionButtonView _nextButton;

        public event Action RewardRequested;
        public event Action NextRequested;

        public void SetNextVisible(bool isVisible)
        {
            ResolveReferences();
            _nextButton.SetVisible(isVisible);
        }

        public void SetNextInteractable(bool isInteractable)
        {
            ResolveReferences();
            _nextButton.SetInteractable(isInteractable);
        }

        public void SetRewardStatus(string localizationKey, params object[] arguments)
        {
            ResolveReferences();
            _rewardStatusText.SetLocalizationKey(localizationKey);
            _rewardStatusText.SetArguments(arguments);
        }

        public void ClearRewardStatus()
        {
            ResolveReferences();
            _rewardStatusText.SetLiteralText(string.Empty);
        }

        public void SetRewardBusy(bool isBusy)
        {
            ResolveReferences();
            _rewardButton.SetBusy(isBusy);
        }

        public void SetRewardInteractable(bool isInteractable)
        {
            ResolveReferences();
            _rewardButton.SetInteractable(isInteractable);
        }

        public void SetRewardVisible(bool isVisible)
        {
            ResolveReferences();
            _rewardButton.SetVisible(isVisible);
            if (rewardStatusText.gameObject.activeSelf != isVisible)
            {
                rewardStatusText.gameObject.SetActive(isVisible);
            }
        }

        protected override void ResolveReferences()
        {
            base.ResolveReferences();
            _rewardStatusText = Resolve<ILocalizedUiTextContent>(rewardStatusText, nameof(rewardStatusText));
            _rewardButton = Resolve<IActionButtonView>(rewardButton, nameof(rewardButton));
            _nextButton = Resolve<IActionButtonView>(nextButton, nameof(nextButton));
        }

        protected override void Listen()
        {
            base.Listen();
            _rewardButton.Clicked += OnRewardClicked;
            _nextButton.Clicked += OnNextClicked;
        }

        protected override void StopListening()
        {
            base.StopListening();
            _rewardButton.Clicked -= OnRewardClicked;
            _nextButton.Clicked -= OnNextClicked;
        }

        private void OnRewardClicked() =>
            RewardRequested?.Invoke();

        private void OnNextClicked() =>
            NextRequested?.Invoke();
    }
}
