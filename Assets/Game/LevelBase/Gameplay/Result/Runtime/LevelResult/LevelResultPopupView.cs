using System;
using UnityArchitect.Systems.Presentation;
using UnityEngine;

namespace Game.Gameplay
{
    public enum LevelResultAction
    {
        Next,
        Retry,
        Skip,
    }

    [DisallowMultipleComponent]
    public class LevelResultPopupView : ResultPopupViewBase
    {
        [SerializeField] private MonoBehaviour nextButton;
        [SerializeField] private MonoBehaviour retryButton;
        [SerializeField] private MonoBehaviour skipButton;

        [SerializeField]
        [Tooltip("Optional origin for reward flights, such as the win art. Falls back to the reward shown on the next button.")]
        private RectTransform rewardOrigin;

        [SerializeField]
        [Tooltip("Optional: shown while the win paid a reward, such as a coin icon and amount on the next button.")]
        private GameObject rewardRoot;

        [SerializeField]
        [Tooltip("Optional: shown instead of the reward when the win paid nothing, such as the plain next label.")]
        private GameObject noRewardRoot;

        [SerializeField]
        [Tooltip("Optional text for the amount the win paid.")]
        private MonoBehaviour rewardAmountText;

        [SerializeField]
        [Tooltip("Optional action button that plays a rewarded ad to pay the win's rewards once more.")]
        private MonoBehaviour doubleRewardButton;

        [SerializeField]
        [Tooltip("Optional text on the double reward button for what the player ends with after its ad: twice the win.")]
        private MonoBehaviour doubleRewardAmountText;

        private IActionButtonView _next;
        private IActionButtonView _retry;
        private IActionButtonView _skip;
        private IUiTextContent _rewardAmount;
        private IActionButtonView _doubleReward;
        private IUiTextContent _doubleRewardAmount;

        public event Action<LevelResultAction> ActionRequested;

        public event Action DoubleRewardRequested;

        public void SetDoubleRewardVisible(bool isVisible)
        {
            ResolveReferences();
            _doubleReward?.SetVisible(isVisible);
        }

        public void SetDoubleRewardAmount(string amount)
        {
            ResolveReferences();
            if (amount != null)
            {
                _doubleRewardAmount?.SetLiteralText(amount);
            }
        }

        public void SetActionVisible(LevelResultAction action, bool isVisible)
        {
            ResolveReferences();
            Button(action).SetVisible(isVisible);
        }

        public RectTransform RewardOrigin => rewardOrigin != null ? rewardOrigin
            : rewardRoot != null && rewardRoot.activeSelf ? rewardRoot.transform as RectTransform : null;

        public void SetReward(string amount)
        {
            ResolveReferences();
            if (rewardRoot != null)
            {
                rewardRoot.SetActive(amount != null);
            }

            if (noRewardRoot != null)
            {
                noRewardRoot.SetActive(amount == null);
            }

            if (amount != null)
            {
                _rewardAmount?.SetLiteralText(amount);
            }
        }

        public void SetActionsBusy(bool isBusy) => SetActionsBusy(isBusy, true);

        internal void SetActionsBusy(bool isBusy, bool showBusyIndicator)
        {
            ResolveReferences();
            foreach (IActionButtonView button in new[] { _next, _retry, _skip, _doubleReward })
            {
                if (button == null)
                {
                    continue;
                }

                button.SetBusy(isBusy && showBusyIndicator);
                button.SetInteractable(!isBusy);
            }

            SetReturnToMenuBusy(isBusy && showBusyIndicator);
            SetReturnToMenuInteractable(!isBusy);
        }

        protected override void ResolveReferences()
        {
            base.ResolveReferences();
            _next = Resolve<IActionButtonView>(nextButton, nameof(nextButton));
            _retry = Resolve<IActionButtonView>(retryButton, nameof(retryButton));
            _skip = Resolve<IActionButtonView>(skipButton, nameof(skipButton));
            _rewardAmount = rewardAmountText == null ? null
                : Resolve<IUiTextContent>(rewardAmountText, nameof(rewardAmountText));
            _doubleReward = doubleRewardButton == null ? null
                : Resolve<IActionButtonView>(doubleRewardButton, nameof(doubleRewardButton));
            _doubleRewardAmount = doubleRewardAmountText == null ? null
                : Resolve<IUiTextContent>(doubleRewardAmountText, nameof(doubleRewardAmountText));
        }

        protected override void Listen()
        {
            base.Listen();
            _next.Clicked += OnNext;
            _retry.Clicked += OnRetry;
            _skip.Clicked += OnSkip;
            if (_doubleReward != null)
            {
                _doubleReward.Clicked += OnDouble;
            }
        }

        protected override void StopListening()
        {
            base.StopListening();
            _next.Clicked -= OnNext;
            _retry.Clicked -= OnRetry;
            _skip.Clicked -= OnSkip;
            if (_doubleReward != null)
            {
                _doubleReward.Clicked -= OnDouble;
            }
        }

        private IActionButtonView Button(LevelResultAction action)
        {
            switch (action)
            {
                case LevelResultAction.Next:
                    return _next;
                case LevelResultAction.Retry:
                    return _retry;
                default:
                    return _skip;
            }
        }

        private void OnNext() => ActionRequested?.Invoke(LevelResultAction.Next);

        private void OnRetry() => ActionRequested?.Invoke(LevelResultAction.Retry);

        private void OnSkip() => ActionRequested?.Invoke(LevelResultAction.Skip);

        private void OnDouble() => DoubleRewardRequested?.Invoke();
    }
}
