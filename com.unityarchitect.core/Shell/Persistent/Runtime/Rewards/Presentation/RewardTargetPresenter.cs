using System;
using UnityArchitect.Platforms.Unity.MVP;
using UnityEngine;

namespace Game.Rewards
{
    /// <summary>
    /// While active, the <see cref="IRewardTarget"/> of its view's kind: rewards fly to it, and its amount (when the
    /// view shows one) holds back what is on its way and counts up as it lands. Main thread only.
    /// </summary>
    public sealed class RewardTargetPresenter : Presenter<RewardTargetView>, IRewardTarget
    {
        private readonly RewardBalances _balances;
        private readonly IRewardTargetRegistry _targets;
        private IDisposable _registration;
        private readonly RewardHold _hold = new RewardHold();

        public RewardTargetPresenter(RewardTargetView view, RewardBalances balances,
            IRewardTargetRegistry targets = null)
            : base(view)
        {
            _balances = balances;
            _targets = targets;
        }

        public string Kind => View.Kind;

        public RectTransform Anchor => IsActive ? View.Anchor : null;

        public void Hold(long amount)
        {
            _hold.Hold(amount);
            Refresh();
        }

        public void HoldUpcoming(long amount)
        {
            _hold.HoldUpcoming(amount, BalanceOfKind());
            Refresh();
        }

        public void ReleaseUpcoming(long amount)
        {
            _hold.ReleaseUpcoming(amount);
            Refresh();
        }

        public void Receive(long amount)
        {
            _hold.Receive(amount);
            Refresh();
        }

        protected override void OnInitialize()
        {
            if (_balances != null)
            {
                _balances.Changed += Refresh;
            }

            Refresh();
        }

        protected override void OnActivate()
        {
            _registration ??= _targets?.Register(this);
        }

        protected override void OnDeactivate()
        {
            _registration?.Dispose();
            _registration = null;
        }

        protected override void OnDispose()
        {
            _registration?.Dispose();
            _registration = null;
            if (_balances != null)
            {
                _balances.Changed -= Refresh;
            }
        }

        private void Refresh()
        {
            if (_balances != null)
            {
                View.ShowAmount(_hold.ShownOf(BalanceOfKind()));
            }
        }

        private long BalanceOfKind() => _balances != null ? _balances.BalanceOf(View.Kind) : 0;
    }
}
