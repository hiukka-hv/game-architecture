using System;
using UnityArchitect.Platforms.Unity.MVP;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Presentation;

namespace Game.Rewards
{
    /// <summary>
    /// Claims on each tap; a tap during a claim is ignored. A claim that pays once turns the button off once paid,
    /// also when it opens already paid. Main thread only.
    /// </summary>
    internal sealed class RewardClaimButtonPresenter : Presenter<RewardClaimButtonPresenter.ButtonView>
    {
        private readonly RewardClaims _claims;
        private readonly ILogService _logging;
        private readonly RewardClaim _claim;
        private readonly Action _claimed;
        private bool _claiming;

        public RewardClaimButtonPresenter(ButtonView view, RewardClaims claims, ILogService logging, RewardClaim claim,
            Action claimed)
            : base(view)
        {
            _claims = claims ?? throw new ArgumentNullException(nameof(claims));
            _logging = (logging ?? throw new ArgumentNullException(nameof(logging))).For<RewardClaimButtonPresenter>();
            _claim = claim ?? throw new ArgumentNullException(nameof(claim));
            _claimed = claimed;
        }

        protected override void OnActivate()
        {
            View.Button.Clicked += OnClicked;
            Render();
        }

        protected override void OnDeactivate() => View.Button.Clicked -= OnClicked;

        protected override void OnDispose() => View.Button.Clicked -= OnClicked;

        private void Render()
        {
            View.Button.SetBusy(_claiming);
            View.Button.SetInteractable(!_claiming && !_claims.WasClaimed(_claim.GrantId));
        }

        private async void OnClicked()
        {
            if (_claiming)
            {
                return;
            }

            _claiming = true;
            Render();
            try
            {
                RewardClaimResult result = await _claims.ClaimAsync(_claim, LifetimeToken);
                if (result.Outcome == RewardClaimOutcome.Failed)
                {
                    _logging.Error("Claiming a reward failed.", result.Error);
                }
                else if (result.Succeeded)
                {
                    _claimed?.Invoke();
                }
            }
            catch (OperationCanceledException) when (LifetimeToken.IsCancellationRequested)
            {
            }
            catch (Exception exception)
            {
                _logging.Error("Claiming a reward failed.", exception);
            }
            finally
            {
                _claiming = false;
                if (!IsDisposed)
                {
                    Render();
                }
            }
        }

        internal sealed class ButtonView : IPresenterView
        {
            public ButtonView(IActionButtonView button) => Button = button;

            public IActionButtonView Button { get; }
        }
    }
}
