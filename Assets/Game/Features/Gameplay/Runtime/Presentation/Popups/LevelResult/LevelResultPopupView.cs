using System;
using UnityArchitect.Systems.Presentation;
using UnityEngine;

namespace Game.Gameplay
{
    /// <summary>A command the level result popup offers besides returning to the menu.</summary>
    public enum LevelResultAction
    {
        Next,
        Retry,
        Skip,
    }

    /// <summary>
    /// The result popup every mode can use: title, summary, next, retry, skip and the way back. Derive from it for
    /// extra controls, or point the mode definition at another popup route.
    /// </summary>
    [DisallowMultipleComponent]
    public class LevelResultPopupView : ResultPopupViewBase
    {
        [SerializeField] private MonoBehaviour nextButton;
        [SerializeField] private MonoBehaviour retryButton;
        [SerializeField] private MonoBehaviour skipButton;

        private IActionButtonView _next;
        private IActionButtonView _retry;
        private IActionButtonView _skip;

        public event Action<LevelResultAction> ActionRequested;

        public void SetActionVisible(LevelResultAction action, bool isVisible)
        {
            ResolveReferences();
            Button(action).SetVisible(isVisible);
        }

        public void SetActionsBusy(bool isBusy)
        {
            ResolveReferences();
            foreach (IActionButtonView button in new[] { _next, _retry, _skip })
            {
                button.SetBusy(isBusy);
                button.SetInteractable(!isBusy);
            }

            SetReturnToMenuBusy(isBusy);
            SetReturnToMenuInteractable(!isBusy);
        }

        protected override void ResolveReferences()
        {
            base.ResolveReferences();
            _next = Resolve<IActionButtonView>(nextButton, nameof(nextButton));
            _retry = Resolve<IActionButtonView>(retryButton, nameof(retryButton));
            _skip = Resolve<IActionButtonView>(skipButton, nameof(skipButton));
        }

        protected override void Listen()
        {
            base.Listen();
            _next.Clicked += OnNext;
            _retry.Clicked += OnRetry;
            _skip.Clicked += OnSkip;
        }

        protected override void StopListening()
        {
            base.StopListening();
            _next.Clicked -= OnNext;
            _retry.Clicked -= OnRetry;
            _skip.Clicked -= OnSkip;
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
    }
}
