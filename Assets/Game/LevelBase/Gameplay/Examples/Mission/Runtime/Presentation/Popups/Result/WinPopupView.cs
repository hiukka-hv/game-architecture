using System;
using UnityEngine;
using UnityArchitect.Systems.Presentation;
using Game.Gameplay;

namespace Game.Mission
{
    /// <summary>The popup shown after a won level: result text, the optional rewarded-ad bonus and the way back.</summary>
    [DisallowMultipleComponent]
    public sealed class WinPopupView : ResultPopupViewBase
    {
        [SerializeField]
        private MonoBehaviour rewardStatusText;

        [SerializeField]
        private MonoBehaviour rewardButton;

        private ILocalizedUiTextContent _rewardStatusText;
        private IActionButtonView _rewardButton;

        public event Action RewardRequested;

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
        }

        protected override void Listen()
        {
            base.Listen();
            _rewardButton.Clicked += OnRewardClicked;
        }

        protected override void StopListening()
        {
            base.StopListening();
            _rewardButton.Clicked -= OnRewardClicked;
        }

        private void OnRewardClicked() =>
            RewardRequested?.Invoke();
    }
}
